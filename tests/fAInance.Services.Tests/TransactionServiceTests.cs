using fAInance.Services.Entities;
using fAInance.Services.Exceptions;
using fAInance.Services.Models;
using fAInance.Services.Services;
using fAInance.Services.Tests.Fixtures;
using MongoDB.Bson;

namespace fAInance.Services.Tests;

[Collection(MongoCollection.Name)]
public class TransactionServiceTests(MongoFixture fixture) : MongoTestBase(fixture)
{
    private Category _salary = null!;
    private Category _rent = null!;
    private Category _groceries = null!;

    private TransactionService Service => new(Context);

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        var categories = new CategoryService(Context);
        _salary = await categories.CreateAsync(new CategoryInput { Name = "Salary", Type = TransactionType.Income, Color = "#2e7d32" });
        _rent = await categories.CreateAsync(new CategoryInput { Name = "Rent", Type = TransactionType.Expense, Color = "#6a1b9a" });
        _groceries = await categories.CreateAsync(new CategoryInput { Name = "Groceries", Type = TransactionType.Expense });
    }

    private static TransactionInput Input(Category category, decimal amount, DateTime date, string? description = null) =>
        new() { Amount = amount, Type = category.Type, CategoryId = category.Id, Date = date, Description = description };

    private Task<TransactionView> AddAsync(Category category, decimal amount, int year, int month, int day) =>
        Service.CreateAsync(Input(category, amount, new DateTime(year, month, day)));

    [Fact]
    public async Task CreateAsync_PersistsTransaction_AndReturnsCategoryData()
    {
        var view = await Service.CreateAsync(Input(_rent, 950m, new DateTime(2026, 3, 1), "March rent"));

        Assert.False(string.IsNullOrEmpty(view.Id));
        Assert.Equal(950m, view.Amount);
        Assert.Equal(TransactionType.Expense, view.Type);
        Assert.Equal(_rent.Id, view.CategoryId);
        Assert.Equal("Rent", view.CategoryName);
        Assert.Equal("#6a1b9a", view.CategoryColor);
        Assert.Equal("March rent", view.Description);
        Assert.Equal(-950m, view.SignedAmount);

        var stored = await Service.GetByIdAsync(view.Id);
        Assert.Equal(view, stored);
    }

    [Fact]
    public async Task CreateAsync_RoundsAmountToCents()
    {
        var view = await Service.CreateAsync(Input(_groceries, 12.345m, new DateTime(2026, 3, 1)));

        Assert.Equal(12.34m, view.Amount); // decimal.Round uses banker's rounding
        Assert.Equal(12.34m, (await Service.GetByIdAsync(view.Id)).Amount);
    }

    [Fact]
    public async Task CreateAsync_StoresDateOnlyAsUtcMidnight()
    {
        var view = await Service.CreateAsync(Input(_groceries, 5m, new DateTime(2026, 3, 1, 18, 45, 0, DateTimeKind.Local)));

        var stored = await Service.GetByIdAsync(view.Id);
        Assert.Equal(new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc), stored.Date);
        Assert.Equal(DateTimeKind.Utc, stored.Date.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateAsync_WithBlankDescription_StoresNull(string? description)
    {
        var view = await Service.CreateAsync(Input(_groceries, 5m, new DateTime(2026, 3, 1), description));

        Assert.Null((await Service.GetByIdAsync(view.Id)).Description);
    }

    [Fact]
    public async Task CreateAsync_TrimsDescription()
    {
        var view = await Service.CreateAsync(Input(_groceries, 5m, new DateTime(2026, 3, 1), "  milk  "));

        Assert.Equal("milk", view.Description);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task CreateAsync_WithNonPositiveAmount_Throws(int amount)
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => Service.CreateAsync(Input(_groceries, amount, new DateTime(2026, 3, 1))));

        Assert.Contains("Amount must be greater than 0.", ex.Errors);
    }

    [Fact]
    public async Task CreateAsync_WithoutDate_Throws()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => Service.CreateAsync(Input(_groceries, 5m, default)));

        Assert.Contains("Date is required.", ex.Errors);
    }

    [Fact]
    public async Task CreateAsync_WithTooLongDescription_Throws()
    {
        var description = new string('x', TransactionInput.DescriptionMaxLength + 1);

        await Assert.ThrowsAsync<ValidationException>(
            () => Service.CreateAsync(Input(_groceries, 5m, new DateTime(2026, 3, 1), description)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-object-id")]
    public async Task CreateAsync_WithMalformedCategoryId_Throws(string categoryId)
    {
        var input = new TransactionInput { Amount = 5m, Type = TransactionType.Expense, CategoryId = categoryId, Date = new DateTime(2026, 3, 1) };

        var ex = await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(input));

        Assert.Contains("Please choose a category.", ex.Errors);
    }

    [Fact]
    public async Task CreateAsync_WithUnknownCategory_Throws()
    {
        var input = new TransactionInput
        {
            Amount = 5m, Type = TransactionType.Expense, CategoryId = ObjectId.GenerateNewId().ToString(), Date = new DateTime(2026, 3, 1)
        };

        var ex = await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(input));

        Assert.Contains("The selected category no longer exists.", ex.Errors);
    }

    [Fact]
    public async Task CreateAsync_WithCategoryOfOtherType_Throws()
    {
        var input = Input(_salary, 100m, new DateTime(2026, 3, 1));
        input.Type = TransactionType.Expense;

        await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(input));
    }

    [Fact]
    public async Task CreateAsync_WithSeveralProblems_ReportsAllErrors()
    {
        var input = new TransactionInput { Amount = 0m, Type = TransactionType.Expense, CategoryId = "", Date = default };

        var ex = await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(input));

        Assert.Equal(3, ex.Errors.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-object-id")]
    public async Task GetByIdAsync_WithMalformedId_ThrowsNotFound(string id)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Service.GetByIdAsync(id));
    }

    [Fact]
    public async Task GetByIdAsync_WithUnknownId_ThrowsNotFound()
    {
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => Service.GetByIdAsync(ObjectId.GenerateNewId().ToString()));

        Assert.Equal(nameof(Transaction), ex.EntityName);
    }

    [Fact]
    public async Task GetByIdAsync_WhenCategoryWasRemoved_UsesPlaceholderName()
    {
        var view = await AddAsync(_groceries, 5m, 2026, 3, 1);
        await Context.Categories.DeleteOneAsync(c => c.Id == _groceries.Id);

        var stored = await Service.GetByIdAsync(view.Id);

        Assert.Equal("(deleted category)", stored.CategoryName);
        Assert.Null(stored.CategoryColor);
    }

    [Fact]
    public async Task GetAsync_WithoutFilter_ReturnsAllNewestFirst()
    {
        var older = await AddAsync(_rent, 900m, 2026, 1, 1);
        var newest = await AddAsync(_groceries, 20m, 2026, 3, 5);
        var middle = await AddAsync(_salary, 3000m, 2026, 2, 28);

        var all = await Service.GetAsync(new TransactionFilter());

        Assert.Equal(new[] { newest.Id, middle.Id, older.Id }, all.Select(t => t.Id));
    }

    [Fact]
    public async Task GetAsync_FiltersByYearAndMonth()
    {
        await AddAsync(_rent, 900m, 2026, 2, 28);
        var march1 = await AddAsync(_rent, 900m, 2026, 3, 1);
        var march31 = await AddAsync(_groceries, 20m, 2026, 3, 31);
        await AddAsync(_rent, 900m, 2026, 4, 1);
        await AddAsync(_rent, 900m, 2025, 3, 15);

        var march = await Service.GetAsync(new TransactionFilter { Year = 2026, Month = 3 });

        Assert.Equal(new[] { march31.Id, march1.Id }, march.Select(t => t.Id));
    }

    [Fact]
    public async Task GetAsync_FiltersByYear()
    {
        await AddAsync(_rent, 900m, 2025, 12, 31);
        await AddAsync(_rent, 900m, 2026, 1, 1);
        await AddAsync(_rent, 900m, 2026, 12, 31);
        await AddAsync(_rent, 900m, 2027, 1, 1);

        var year = await Service.GetAsync(new TransactionFilter { Year = 2026 });

        Assert.Equal(2, year.Count);
        Assert.All(year, t => Assert.Equal(2026, t.Date.Year));
    }

    [Fact]
    public async Task GetAsync_FiltersByType()
    {
        await AddAsync(_rent, 900m, 2026, 3, 1);
        var income = await AddAsync(_salary, 3000m, 2026, 3, 1);

        var result = await Service.GetAsync(new TransactionFilter { Type = TransactionType.Income });

        Assert.Equal(income.Id, Assert.Single(result).Id);
    }

    [Fact]
    public async Task GetAsync_FiltersByCategory()
    {
        await AddAsync(_rent, 900m, 2026, 3, 1);
        var food = await AddAsync(_groceries, 20m, 2026, 3, 2);

        var result = await Service.GetAsync(new TransactionFilter { CategoryId = _groceries.Id });

        Assert.Equal(food.Id, Assert.Single(result).Id);
    }

    [Fact]
    public async Task GetAsync_WithLimit_ReturnsNewestOnly()
    {
        await AddAsync(_groceries, 1m, 2026, 3, 1);
        var second = await AddAsync(_groceries, 2m, 2026, 3, 2);
        var third = await AddAsync(_groceries, 3m, 2026, 3, 3);

        var result = await Service.GetAsync(new TransactionFilter { Limit = 2 });

        Assert.Equal(new[] { third.Id, second.Id }, result.Select(t => t.Id));
    }

    [Fact]
    public async Task GetAsync_WithMonthButNoYear_Throws()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Service.GetAsync(new TransactionFilter { Month = 3 }));
    }

    [Theory]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    [InlineData(1800, 1)]
    public async Task GetAsync_WithOutOfRangeMonth_Throws(int year, int month)
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => Service.GetAsync(new TransactionFilter { Year = year, Month = month }));
    }

    [Fact]
    public async Task GetAsync_WithMalformedCategoryId_Throws()
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => Service.GetAsync(new TransactionFilter { CategoryId = "nope" }));
    }

    [Fact]
    public async Task UpdateAsync_ReplacesAllEditableFields()
    {
        var created = await Service.CreateAsync(Input(_groceries, 20m, new DateTime(2026, 3, 1), "food"));

        var updated = await Service.UpdateAsync(created.Id, Input(_salary, 3000.456m, new DateTime(2026, 3, 25), " pay "));

        Assert.Equal(created.Id, updated.Id);
        var stored = await Service.GetByIdAsync(created.Id);
        Assert.Equal(3000.46m, stored.Amount);
        Assert.Equal(TransactionType.Income, stored.Type);
        Assert.Equal(_salary.Id, stored.CategoryId);
        Assert.Equal("Salary", stored.CategoryName);
        Assert.Equal("pay", stored.Description);
        Assert.Equal(new DateTime(2026, 3, 25, 0, 0, 0, DateTimeKind.Utc), stored.Date);
    }

    [Fact]
    public async Task UpdateAsync_WithInvalidInput_Throws_AndKeepsOriginal()
    {
        var created = await AddAsync(_groceries, 20m, 2026, 3, 1);

        await Assert.ThrowsAsync<ValidationException>(
            () => Service.UpdateAsync(created.Id, Input(_groceries, -5m, new DateTime(2026, 3, 1))));

        Assert.Equal(20m, (await Service.GetByIdAsync(created.Id)).Amount);
    }

    [Fact]
    public async Task UpdateAsync_WithUnknownId_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(
            () => Service.UpdateAsync(ObjectId.GenerateNewId().ToString(), Input(_groceries, 5m, new DateTime(2026, 3, 1))));
    }

    [Fact]
    public async Task DeleteAsync_RemovesTransaction()
    {
        var created = await AddAsync(_groceries, 20m, 2026, 3, 1);

        await Service.DeleteAsync(created.Id);

        await Assert.ThrowsAsync<NotFoundException>(() => Service.GetByIdAsync(created.Id));
    }

    [Theory]
    [InlineData("not-an-object-id")]
    [InlineData("")]
    public async Task DeleteAsync_WithMalformedId_ThrowsNotFound(string id)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Service.DeleteAsync(id));
    }

    [Fact]
    public async Task DeleteAsync_WithUnknownId_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Service.DeleteAsync(ObjectId.GenerateNewId().ToString()));
    }

    [Fact]
    public async Task GetMonthlySummaryAsync_ComputesTotalsBalanceAndCategoryShares()
    {
        await AddAsync(_salary, 3000m, 2026, 3, 25);
        await AddAsync(_rent, 900m, 2026, 3, 1);
        await AddAsync(_groceries, 60m, 2026, 3, 5);
        await AddAsync(_groceries, 40m, 2026, 3, 20);
        await AddAsync(_rent, 900m, 2026, 4, 1); // other month, ignored

        var summary = await Service.GetMonthlySummaryAsync(2026, 3);

        Assert.Equal(2026, summary.Year);
        Assert.Equal(3, summary.Month);
        Assert.Equal(3000m, summary.TotalIncome);
        Assert.Equal(1000m, summary.TotalExpenses);
        Assert.Equal(2000m, summary.Balance);
        Assert.Equal(4, summary.TransactionCount);

        Assert.Collection(summary.ExpensesByCategory,
            rent =>
            {
                Assert.Equal(_rent.Id, rent.CategoryId);
                Assert.Equal("Rent", rent.CategoryName);
                Assert.Equal("#6a1b9a", rent.CategoryColor);
                Assert.Equal(900m, rent.Total);
                Assert.Equal(0.9m, rent.Share);
            },
            food =>
            {
                Assert.Equal(_groceries.Id, food.CategoryId);
                Assert.Equal(100m, food.Total);
                Assert.Equal(0.1m, food.Share);
            });

        var salary = Assert.Single(summary.IncomeByCategory);
        Assert.Equal(_salary.Id, salary.CategoryId);
        Assert.Equal(1m, salary.Share);
    }

    [Fact]
    public async Task GetMonthlySummaryAsync_ForEmptyMonth_ReturnsZeros()
    {
        var summary = await Service.GetMonthlySummaryAsync(2026, 3);

        Assert.Equal(0m, summary.TotalIncome);
        Assert.Equal(0m, summary.TotalExpenses);
        Assert.Equal(0m, summary.Balance);
        Assert.Equal(0, summary.TransactionCount);
        Assert.Empty(summary.ExpensesByCategory);
        Assert.Empty(summary.IncomeByCategory);
    }

    [Theory]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    [InlineData(10000, 1)]
    public async Task GetMonthlySummaryAsync_WithOutOfRangeMonth_Throws(int year, int month)
    {
        await Assert.ThrowsAsync<ValidationException>(() => Service.GetMonthlySummaryAsync(year, month));
    }
}
