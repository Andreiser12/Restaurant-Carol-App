using RestaurantCarol.Application.Contexts;
using RestaurantCarol.Application.Settings;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Exceptions;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Shared.DTOs.Menu;
using RestaurantCarol.Shared.Validation;
using Xunit;
using DomainEnums = RestaurantCarol.Domain.Enums;
using SharedEnums = RestaurantCarol.Shared.Enums;

namespace RestaurantCarol.Tests;

/// <summary>Adding a menu category (manager, Menu management page).</summary>
public class CategoryTests
{
    /// <summary>Only the category methods are used; the rest of the repository is not needed here.</summary>
    private sealed class FakeMenuRepository : IMenuRepository
    {
        public List<Category> Categories { get; } = new()
        {
            new Category { Id = 1, Name = "Soups", Type = DomainEnums.CategoryType.Food },
            new Category { Id = 2, Name = "Soft Drinks", Type = DomainEnums.CategoryType.Drinks }
        };

        public Task<List<Category>> GetCategoriesAsync(DomainEnums.CategoryType? type = null) =>
            Task.FromResult(Categories.Where(c => type is null || c.Type == type).ToList());

        public Task<int> AddCategoryAsync(Category category)
        {
            category.Id = Categories.Max(c => c.Id) + 1;
            Categories.Add(category);
            return Task.FromResult(category.Id);
        }

        public Task<List<Dish>> GetDishesAsync(int? categoryId = null, string? search = null, List<int>? excludedAllergenIds = null) => throw new NotSupportedException();
        public Task<List<Dish>> GetPopularDishesAsync(int top = 3) => throw new NotSupportedException();
        public Task<Dish?> GetDishByIdAsync(int id) => throw new NotSupportedException();
        public Task<List<Allergen>> GetAllergensAsync() => throw new NotSupportedException();
        public Task<bool> IsDishNameTakenAsync(string name, int excludeDishId) => throw new NotSupportedException();
        public Task<int> AddDishAsync(Dish dish) => throw new NotSupportedException();
        public Task UpdateDishAsync(Dish dish) => throw new NotSupportedException();
        public Task<string?> DeleteDishAsync(int id) => throw new NotSupportedException();
        public Task<List<Dish>> GetLowStockDishesAsync(int threshold) => throw new NotSupportedException();
    }

    private static (MenuContext context, FakeMenuRepository repository) Create()
    {
        var repository = new FakeMenuRepository();
        return (new MenuContext(repository, new OrderSettings()), repository);
    }

    [Fact]
    public async Task ANewCategoryIsSavedWithItsTrimmedNameAndType()
    {
        var (context, repository) = Create();

        var category = await context.AddCategoryAsync(new CategoryCreateRequest { Name = "  Cocktails ", Type = SharedEnums.CategoryType.Drinks });

        Assert.Equal("Cocktails", category.Name);
        Assert.Equal(SharedEnums.CategoryType.Drinks, category.Type);
        Assert.Equal(3, category.Id);
        Assert.Contains(repository.Categories, c => c.Name == "Cocktails" && c.Type == DomainEnums.CategoryType.Drinks);
    }

    [Theory]
    [InlineData("Soups")]
    [InlineData("soups")]
    [InlineData(" SOFT DRINKS ")]
    public async Task AnExistingNameIsRejectedWhateverTheLetterCase(string name)
    {
        var (context, repository) = Create();

        var error = await Assert.ThrowsAsync<ValidationBadRequestException>(
            () => context.AddCategoryAsync(new CategoryCreateRequest { Name = name }));

        Assert.Contains("already exists", error.Message);
        Assert.Equal(2, repository.Categories.Count);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("Burgers", true)]
    [InlineData("<b>Burgers</b>", false)]
    public void TheNameIsValidated(string name, bool valid)
    {
        var request = new CategoryCreateRequest { Name = name };
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();

        var ok = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            request, new System.ComponentModel.DataAnnotations.ValidationContext(request), results, validateAllProperties: true);

        Assert.Equal(valid, ok);
    }
}
