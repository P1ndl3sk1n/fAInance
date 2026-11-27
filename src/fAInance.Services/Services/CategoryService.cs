using System.Text.RegularExpressions;
using fAInance.Services.Entities;
using fAInance.Services.Exceptions;
using fAInance.Services.Models;
using MongoDB.Driver;

namespace fAInance.Services.Services;

public partial class CategoryService(MongoContext context) : ICategoryService
{
    private static readonly (string Name, TransactionType Type, string Color)[] Defaults =
    [
        ("Salary", TransactionType.Income, "#2e7d32"),
        ("Freelance", TransactionType.Income, "#00897b"),
        ("Other income", TransactionType.Income, "#7cb342"),
        ("Groceries", TransactionType.Expense, "#ef6c00"),
        ("Rent", TransactionType.Expense, "#6a1b9a"),
        ("Utilities", TransactionType.Expense, "#1565c0"),
        ("Transport", TransactionType.Expense, "#00838f"),
        ("Dining out", TransactionType.Expense, "#d84315"),
        ("Entertainment", TransactionType.Expense, "#ad1457"),
        ("Health", TransactionType.Expense, "#c62828"),
    ];

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();

    public async Task<IReadOnlyList<Category>> GetAllAsync(TransactionType? type = null, CancellationToken cancellationToken = default)
    {
        var filter = type is null
            ? Builders<Category>.Filter.Empty
            : Builders<Category>.Filter.Eq(c => c.Type, type.Value);

        return await context.Categories
            .Find(filter)
            .SortBy(c => c.Type).ThenBy(c => c.NameNormalized)
            .ToListAsync(cancellationToken);
    }

    public async Task<Category> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!MongoContext.IsValidId(id))
            throw new NotFoundException(nameof(Category), id);

        return await context.Categories.Find(c => c.Id == id).FirstOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException(nameof(Category), id);
    }

    public async Task<Category> CreateAsync(CategoryInput input, CancellationToken cancellationToken = default)
    {
        var (name, color) = Validate(input);
        await EnsureNameIsFreeAsync(name, input.Type, excludeId: null, cancellationToken);

        var category = new Category
        {
            Name = name,
            NameNormalized = Normalize(name),
            Type = input.Type,
            Color = color,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            await context.Categories.InsertOneAsync(category, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw DuplicateName(name, input.Type);
        }

        return category;
    }

    public async Task<Category> UpdateAsync(string id, CategoryInput input, CancellationToken cancellationToken = default)
    {
        var existing = await GetByIdAsync(id, cancellationToken);
        var (name, color) = Validate(input);
        await EnsureNameIsFreeAsync(name, input.Type, excludeId: id, cancellationToken);

        if (existing.Type != input.Type && await IsInUseAsync(id, cancellationToken))
            throw new ValidationException(
                $"\"{existing.Name}\" already has transactions, so its type can't be changed.");

        existing.Name = name;
        existing.NameNormalized = Normalize(name);
        existing.Type = input.Type;
        existing.Color = color;

        try
        {
            await context.Categories.ReplaceOneAsync(c => c.Id == id, existing, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw DuplicateName(name, input.Type);
        }

        return existing;
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var existing = await GetByIdAsync(id, cancellationToken);

        var usage = await context.Transactions.CountDocumentsAsync(t => t.CategoryId == id, cancellationToken: cancellationToken);
        if (usage > 0)
            throw new ValidationException(
                $"\"{existing.Name}\" is used by {usage} transaction(s). Move or delete them first.");

        await context.Categories.DeleteOneAsync(c => c.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> GetUsageCountsAsync(CancellationToken cancellationToken = default)
    {
        var groups = await context.Transactions.Aggregate()
            .Group(t => t.CategoryId, g => new { CategoryId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return groups.ToDictionary(g => g.CategoryId, g => g.Count);
    }

    public async Task EnsureDefaultsAsync(CancellationToken cancellationToken = default)
    {
        if (await context.Categories.EstimatedDocumentCountAsync(cancellationToken: cancellationToken) > 0)
            return;

        var now = DateTime.UtcNow;
        var categories = Defaults.Select(d => new Category
        {
            Name = d.Name,
            NameNormalized = Normalize(d.Name),
            Type = d.Type,
            Color = d.Color,
            CreatedAt = now
        });

        await context.Categories.InsertManyAsync(categories, cancellationToken: cancellationToken);
    }

    private static (string Name, string? Color) Validate(CategoryInput input)
    {
        var errors = new List<string>();
        var name = input.Name?.Trim() ?? string.Empty;

        if (name.Length == 0)
            errors.Add("Category name is required.");
        else if (name.Length > CategoryInput.NameMaxLength)
            errors.Add($"Category name must be at most {CategoryInput.NameMaxLength} characters.");

        if (!Enum.IsDefined(input.Type))
            errors.Add("Category type must be Income or Expense.");

        var color = string.IsNullOrWhiteSpace(input.Color) ? null : input.Color.Trim();
        if (color is not null && !HexColor().IsMatch(color))
            errors.Add("Colour must be a hex value like #4caf50.");

        if (errors.Count > 0)
            throw new ValidationException(errors);

        return (name, color);
    }

    private async Task EnsureNameIsFreeAsync(string name, TransactionType type, string? excludeId, CancellationToken cancellationToken)
    {
        var builder = Builders<Category>.Filter;
        var filter = builder.Eq(c => c.Type, type) & builder.Eq(c => c.NameNormalized, Normalize(name));
        if (excludeId is not null)
            filter &= builder.Ne(c => c.Id, excludeId);

        if (await context.Categories.Find(filter).AnyAsync(cancellationToken))
            throw DuplicateName(name, type);
    }

    private Task<bool> IsInUseAsync(string id, CancellationToken cancellationToken) =>
        context.Transactions.Find(t => t.CategoryId == id).AnyAsync(cancellationToken);

    private static ValidationException DuplicateName(string name, TransactionType type) =>
        new($"An {type.ToString().ToLowerInvariant()} category named \"{name}\" already exists.");

    private static string Normalize(string name) => name.Trim().ToLowerInvariant();
}
