using fAInance.Services.Entities;
using fAInance.Services.Exceptions;
using fAInance.Services.Models;
using fAInance.Services.Services;
using fAInance.Services.Tests.Fixtures;
using MongoDB.Bson;
using MongoDB.Driver;

namespace fAInance.Services.Tests;

[Collection(MongoCollection.Name)]
public class CategoryServiceTests(MongoFixture fixture) : MongoTestBase(fixture)
{
    private CategoryService Service => new(Context);

    private static CategoryInput Input(string name, TransactionType type = TransactionType.Expense, string? color = null) =>
        new() { Name = name, Type = type, Color = color };

    private async Task AddTransactionAsync(Category category) =>
        await Context.Transactions.InsertOneAsync(new Transaction
        {
            Amount = 10m,
            Type = category.Type,
            CategoryId = category.Id,
            Date = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc)
        });

    [Fact]
    public async Task CreateAsync_PersistsCategory_WithTrimmedNameAndColor()
    {
        var created = await Service.CreateAsync(Input("  Groceries  ", TransactionType.Expense, " #ef6c00 "));

        Assert.False(string.IsNullOrEmpty(created.Id));
        Assert.Equal("Groceries", created.Name);
        Assert.Equal("groceries", created.NameNormalized);
        Assert.Equal("#ef6c00", created.Color);

        var stored = await Service.GetByIdAsync(created.Id);
        Assert.Equal("Groceries", stored.Name);
        Assert.Equal(TransactionType.Expense, stored.Type);
        Assert.Equal("#ef6c00", stored.Color);
    }

    [Fact]
    public async Task CreateAsync_WithBlankColor_StoresNullColor()
    {
        var created = await Service.CreateAsync(Input("Rent", color: "   "));

        Assert.Null(created.Color);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateAsync_WithoutName_Throws(string name)
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(Input(name)));

        Assert.Contains("Category name is required.", ex.Errors);
    }

    [Fact]
    public async Task CreateAsync_WithTooLongName_Throws()
    {
        var name = new string('a', CategoryInput.NameMaxLength + 1);

        await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(Input(name)));
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#fff")]
    [InlineData("#12345g")]
    public async Task CreateAsync_WithInvalidColor_Throws(string color)
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(Input("Rent", color: color)));

        Assert.Contains("Colour must be a hex value like #4caf50.", ex.Errors);
    }

    [Fact]
    public async Task CreateAsync_WithUndefinedType_Throws()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(Input("Rent", (TransactionType)42)));
    }

    [Fact]
    public async Task CreateAsync_WithDuplicateNameOfSameType_IgnoringCase_Throws()
    {
        await Service.CreateAsync(Input("Groceries"));

        await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(Input("GROCERIES")));
    }

    [Fact]
    public async Task CreateAsync_SameNameForDifferentType_IsAllowed()
    {
        await Service.CreateAsync(Input("Other", TransactionType.Expense));
        await Service.CreateAsync(Input("Other", TransactionType.Income));

        Assert.Equal(2, (await Service.GetAllAsync()).Count);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsCategoriesSortedByTypeThenName()
    {
        await Service.CreateAsync(Input("Rent", TransactionType.Expense));
        await Service.CreateAsync(Input("Salary", TransactionType.Income));
        await Service.CreateAsync(Input("Dining out", TransactionType.Expense));
        await Service.CreateAsync(Input("bonus", TransactionType.Income));

        var all = await Service.GetAllAsync();

        // Enum is stored as a string, so the server sorts "Expense" before "Income".
        Assert.Equal(new[] { "Dining out", "Rent", "bonus", "Salary" }, all.Select(c => c.Name));
    }

    [Fact]
    public async Task GetAllAsync_FiltersByType()
    {
        await Service.CreateAsync(Input("Rent", TransactionType.Expense));
        await Service.CreateAsync(Input("Salary", TransactionType.Income));

        var income = await Service.GetAllAsync(TransactionType.Income);

        var only = Assert.Single(income);
        Assert.Equal("Salary", only.Name);
    }

    [Fact]
    public async Task GetAllAsync_OnEmptyDatabase_ReturnsEmptyList()
    {
        Assert.Empty(await Service.GetAllAsync());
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

        Assert.Equal(nameof(Category), ex.EntityName);
    }

    [Fact]
    public async Task UpdateAsync_ChangesNameTypeAndColor()
    {
        var created = await Service.CreateAsync(Input("Side gig", TransactionType.Expense));

        var updated = await Service.UpdateAsync(created.Id, Input("Freelance", TransactionType.Income, "#00897b"));

        Assert.Equal(created.Id, updated.Id);
        var stored = await Service.GetByIdAsync(created.Id);
        Assert.Equal("Freelance", stored.Name);
        Assert.Equal("freelance", stored.NameNormalized);
        Assert.Equal(TransactionType.Income, stored.Type);
        Assert.Equal("#00897b", stored.Color);
    }

    [Fact]
    public async Task UpdateAsync_KeepingOwnName_IsAllowed()
    {
        var created = await Service.CreateAsync(Input("Rent"));

        var updated = await Service.UpdateAsync(created.Id, Input("rent", color: "#6a1b9a"));

        Assert.Equal("rent", updated.Name);
    }

    [Fact]
    public async Task UpdateAsync_ToNameOfAnotherCategory_Throws()
    {
        await Service.CreateAsync(Input("Rent"));
        var other = await Service.CreateAsync(Input("Utilities"));

        await Assert.ThrowsAsync<ValidationException>(() => Service.UpdateAsync(other.Id, Input("Rent")));
    }

    [Fact]
    public async Task UpdateAsync_ChangingTypeOfUsedCategory_Throws()
    {
        var category = await Service.CreateAsync(Input("Rent", TransactionType.Expense));
        await AddTransactionAsync(category);

        await Assert.ThrowsAsync<ValidationException>(
            () => Service.UpdateAsync(category.Id, Input("Rent", TransactionType.Income)));
    }

    [Fact]
    public async Task UpdateAsync_WithUnknownId_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(
            () => Service.UpdateAsync(ObjectId.GenerateNewId().ToString(), Input("Rent")));
    }

    [Fact]
    public async Task DeleteAsync_RemovesUnusedCategory()
    {
        var category = await Service.CreateAsync(Input("Rent"));

        await Service.DeleteAsync(category.Id);

        await Assert.ThrowsAsync<NotFoundException>(() => Service.GetByIdAsync(category.Id));
    }

    [Fact]
    public async Task DeleteAsync_CategoryInUse_Throws()
    {
        var category = await Service.CreateAsync(Input("Rent"));
        await AddTransactionAsync(category);

        await Assert.ThrowsAsync<ValidationException>(() => Service.DeleteAsync(category.Id));
        Assert.NotNull(await Service.GetByIdAsync(category.Id));
    }

    [Fact]
    public async Task DeleteAsync_WithUnknownId_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Service.DeleteAsync(ObjectId.GenerateNewId().ToString()));
    }

    [Fact]
    public async Task GetUsageCountsAsync_CountsTransactionsPerCategory()
    {
        var rent = await Service.CreateAsync(Input("Rent"));
        var food = await Service.CreateAsync(Input("Groceries"));
        await Service.CreateAsync(Input("Unused"));
        await AddTransactionAsync(rent);
        await AddTransactionAsync(food);
        await AddTransactionAsync(food);

        var counts = await Service.GetUsageCountsAsync();

        Assert.Equal(2, counts.Count);
        Assert.Equal(1, counts[rent.Id]);
        Assert.Equal(2, counts[food.Id]);
    }

    [Fact]
    public async Task EnsureDefaultsAsync_OnEmptyDatabase_SeedsDefaults()
    {
        await Service.EnsureDefaultsAsync();

        var all = await Service.GetAllAsync();
        Assert.Equal(10, all.Count);
        Assert.Contains(all, c => c.Name == "Salary" && c.Type == TransactionType.Income);
        Assert.Contains(all, c => c.Name == "Groceries" && c.Type == TransactionType.Expense);
    }

    [Fact]
    public async Task EnsureDefaultsAsync_WhenCategoriesExist_DoesNothing()
    {
        await Service.CreateAsync(Input("Mine"));

        await Service.EnsureDefaultsAsync();

        var only = Assert.Single(await Service.GetAllAsync());
        Assert.Equal("Mine", only.Name);
    }

    [Fact]
    public async Task EnsureDefaultsAsync_CalledTwice_SeedsOnce()
    {
        await Service.EnsureDefaultsAsync();
        await Service.EnsureDefaultsAsync();

        Assert.Equal(10, await Context.Categories.CountDocumentsAsync(FilterDefinition<Category>.Empty));
    }
}
