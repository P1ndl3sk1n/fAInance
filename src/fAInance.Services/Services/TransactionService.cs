using fAInance.Services.Entities;
using fAInance.Services.Exceptions;
using fAInance.Services.Models;
using MongoDB.Driver;

namespace fAInance.Services.Services;

public class TransactionService(MongoContext context) : ITransactionService
{
    private const string UnknownCategory = "(deleted category)";

    public async Task<IReadOnlyList<TransactionView>> GetAsync(TransactionFilter filter, CancellationToken cancellationToken = default)
    {
        var transactions = await context.Transactions
            .Find(BuildFilter(filter))
            .SortByDescending(t => t.Date).ThenByDescending(t => t.CreatedAt)
            .Limit(filter.Limit is > 0 ? filter.Limit : null)
            .ToListAsync(cancellationToken);
        var categories = await LoadCategoriesAsync(cancellationToken);
        return transactions.Select(t => ToView(t, categories)).ToList();
    }

    public async Task<TransactionView> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var transaction = await FindAsync(id, cancellationToken);
        var categories = await LoadCategoriesAsync(cancellationToken);
        return ToView(transaction, categories);
    }

    public async Task<TransactionView> CreateAsync(TransactionInput input, CancellationToken cancellationToken = default)
    {
        var category = await ValidateAsync(input, cancellationToken);

        var transaction = new Transaction
        {
            Amount = decimal.Round(input.Amount, 2),
            Type = input.Type,
            CategoryId = category.Id,
            Description = CleanDescription(input.Description),
            Date = ToUtcDate(input.Date),
            CreatedAt = DateTime.UtcNow
        };

        await context.Transactions.InsertOneAsync(transaction, cancellationToken: cancellationToken);
        return ToView(transaction, category);
    }

    public async Task<TransactionView> UpdateAsync(string id, TransactionInput input, CancellationToken cancellationToken = default)
    {
        var transaction = await FindAsync(id, cancellationToken);
        var category = await ValidateAsync(input, cancellationToken);

        transaction.Amount = decimal.Round(input.Amount, 2);
        transaction.Type = input.Type;
        transaction.CategoryId = category.Id;
        transaction.Description = CleanDescription(input.Description);
        transaction.Date = ToUtcDate(input.Date);

        await context.Transactions.ReplaceOneAsync(t => t.Id == id, transaction, cancellationToken: cancellationToken);
        return ToView(transaction, category);
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!MongoContext.IsValidId(id))
            throw new NotFoundException(nameof(Transaction), id);

        var result = await context.Transactions.DeleteOneAsync(t => t.Id == id, cancellationToken);
        if (result.DeletedCount == 0)
            throw new NotFoundException(nameof(Transaction), id);
    }

    public async Task<MonthlySummary> GetMonthlySummaryAsync(int year, int month, CancellationToken cancellationToken = default)
    {
        ValidateMonth(year, month);

        var monthItems = await GetAsync(new TransactionFilter { Year = year, Month = month }, cancellationToken);
        var income = monthItems.Where(t => t.Type == TransactionType.Income).ToList();
        var expenses = monthItems.Where(t => t.Type == TransactionType.Expense).ToList();

        var totalIncome = income.Sum(t => t.Amount);
        var totalExpenses = expenses.Sum(t => t.Amount);

        return new MonthlySummary(
            year,
            month,
            totalIncome,
            totalExpenses,
            monthItems.Count,
            GroupByCategory(expenses, totalExpenses),
            GroupByCategory(income, totalIncome));
    }

    private static IReadOnlyList<CategoryTotal> GroupByCategory(IEnumerable<TransactionView> items, decimal grandTotal) =>
        items
            .GroupBy(t => t.CategoryId)
            .Select(g =>
            {
                var first = g.First();
                var total = g.Sum(t => t.Amount);
                var share = grandTotal == 0 ? 0 : total / grandTotal;
                return new CategoryTotal(g.Key, first.CategoryName, first.CategoryColor, total, share);
            })
            .OrderByDescending(c => c.Total)
            .ToList();

    private FilterDefinition<Transaction> BuildFilter(TransactionFilter filter)
    {
        var builder = Builders<Transaction>.Filter;
        var result = builder.Empty;

        if (filter.Year is not null || filter.Month is not null)
        {
            if (filter.Year is null)
                throw new ValidationException("A year is required when filtering by month.");

            DateTime from, to;
            if (filter.Month is null)
            {
                ValidateMonth(filter.Year.Value, 1);
                from = new DateTime(filter.Year.Value, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                to = from.AddYears(1);
            }
            else
            {
                ValidateMonth(filter.Year.Value, filter.Month.Value);
                from = new DateTime(filter.Year.Value, filter.Month.Value, 1, 0, 0, 0, DateTimeKind.Utc);
                to = from.AddMonths(1);
            }

            result &= builder.Gte(t => t.Date, from) & builder.Lt(t => t.Date, to);
        }

        if (filter.Type is not null)
            result &= builder.Eq(t => t.Type, filter.Type.Value);

        if (!string.IsNullOrWhiteSpace(filter.CategoryId))
        {
            if (!MongoContext.IsValidId(filter.CategoryId))
                throw new ValidationException("Unknown category.");
            result &= builder.Eq(t => t.CategoryId, filter.CategoryId);
        }

        return result;
    }

    private async Task<Category> ValidateAsync(TransactionInput input, CancellationToken cancellationToken)
    {
        var errors = new List<string>();

        if (input.Amount <= 0)
            errors.Add("Amount must be greater than 0.");
        if (!Enum.IsDefined(input.Type))
            errors.Add("Type must be Income or Expense.");
        if (input.Date == default)
            errors.Add("Date is required.");
        if (input.Description?.Trim().Length > TransactionInput.DescriptionMaxLength)
            errors.Add($"Description must be at most {TransactionInput.DescriptionMaxLength} characters.");

        Category? category = null;
        if (!MongoContext.IsValidId(input.CategoryId))
        {
            errors.Add("Please choose a category.");
        }
        else
        {
            category = await context.Categories.Find(c => c.Id == input.CategoryId).FirstOrDefaultAsync(cancellationToken);
            if (category is null)
                errors.Add("The selected category no longer exists.");
            else if (category.Type != input.Type)
                errors.Add($"\"{category.Name}\" is an {category.Type.ToString().ToLowerInvariant()} category, so it can't be used for {input.Type.ToString().ToLowerInvariant()} transactions.");
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        return category!;
    }

    private async Task<Transaction> FindAsync(string id, CancellationToken cancellationToken)
    {
        if (!MongoContext.IsValidId(id))
            throw new NotFoundException(nameof(Transaction), id);

        return await context.Transactions.Find(t => t.Id == id).FirstOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException(nameof(Transaction), id);
    }

    private async Task<Dictionary<string, Category>> LoadCategoriesAsync(CancellationToken cancellationToken)
    {
        var categories = await context.Categories.Find(Builders<Category>.Filter.Empty).ToListAsync(cancellationToken);
        return categories.ToDictionary(c => c.Id);
    }

    private static TransactionView ToView(Transaction t, IReadOnlyDictionary<string, Category> categories) =>
        ToView(t, categories.GetValueOrDefault(t.CategoryId));

    private static TransactionView ToView(Transaction t, Category? category) =>
        new(t.Id, t.Amount, t.Type, t.CategoryId,
            category?.Name ?? UnknownCategory, category?.Color,
            t.Description, t.Date);

    private static void ValidateMonth(int year, int month)
    {
        if (year is < 1900 or > 9999 || month is < 1 or > 12)
            throw new ValidationException("Year or month is out of range.");
    }

    private static string? CleanDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    /// <summary>Keeps only the calendar date and stores it as UTC midnight, so it never shifts across time zones.</summary>
    private static DateTime ToUtcDate(DateTime date) => DateTime.SpecifyKind(date.Date, DateTimeKind.Utc);
}
