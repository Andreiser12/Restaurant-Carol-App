using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.Application.Contexts;
using RestaurantCarol.Application.Images;
using RestaurantCarol.Infrastructure.FileStorage;
using RestaurantCarol.Shared.DTOs.Menu;
using RestaurantCarol.Shared.Validation;
using RestaurantCarol.Infrastructure.ResponseHandling;
using SharedEnums = RestaurantCarol.Shared.Enums;

namespace RestaurantCarol.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MenuController : ControllerBase
{
    private readonly MenuContext _menuContext;
    private readonly ImageUploadService _imageUploadService;

    public MenuController(MenuContext menuContext, ImageUploadService imageUploadService)
    {
        _menuContext = menuContext;
        _imageUploadService = imageUploadService;
    }

    // ---------------------------------------------------------------- public (anyone, guests too)

    [HttpGet("categories")]
    public async Task<ActionResult<Envelope<List<CategoryDto>>>> GetCategories([FromQuery] SharedEnums.CategoryType? type = null)
    {
        return this.OkEnvelope(await _menuContext.GetCategoriesAsync(type));
    }

    [HttpGet("dishes")]
    public async Task<ActionResult<Envelope<List<DishDto>>>> GetDishes(
        [FromQuery] int? categoryId = null,
        [FromQuery] string? search = null,
        [FromQuery] string? excludedAllergens = null)
    {
        List<int>? excludedIds = null;
        if (!string.IsNullOrWhiteSpace(excludedAllergens))
        {
            excludedIds = excludedAllergens
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out var id) ? id : 0)
                .Where(id => id > 0)
                .ToList();
        }

        var dishes = await _menuContext.GetDishesAsync(categoryId, search, excludedIds);
        return this.OkEnvelope(dishes.Select(WithImageUrl).ToList());
    }

    [HttpGet("dishes/popular")]
    public async Task<ActionResult<Envelope<List<DishDto>>>> GetPopularDishes([FromQuery] int top = 3)
    {
        var dishes = await _menuContext.GetPopularDishesAsync(top);
        return this.OkEnvelope(dishes.Select(WithImageUrl).ToList());
    }

    [HttpGet("dishes/{id:int}")]
    public async Task<ActionResult<Envelope<DishDto>>> GetDishById(int id)
    {
        var dish = await _menuContext.GetDishAsync(id);
        if (dish == null)
            return this.ErrorEnvelope("The dish does not exist.", StatusCodes.Status404NotFound);
        return this.OkEnvelope(WithImageUrl(dish));
    }

    [HttpGet("allergens")]
    public async Task<ActionResult<Envelope<List<AllergenDto>>>> GetAllergens()
    {
        return this.OkEnvelope(await _menuContext.GetAllergensAsync());
    }

    // ---------------------------------------------------------------- administration (manager)

    [HttpPost("categories")]
    [Authorize(Roles = Roles.MenuManagement)]
    public async Task<ActionResult<Envelope<CategoryDto>>> AddCategory([FromBody] CategoryCreateRequest request)
    {
        // [ApiController] checks the validation attributes of CategoryCreateRequest first (400 if not valid)
        var category = await _menuContext.AddCategoryAsync(request);
        return StatusCode(StatusCodes.Status201Created, Envelope.Ok(category));
    }

    [HttpPost("dishes")]
    [Authorize(Roles = Roles.MenuManagement)]
    public async Task<ActionResult<Envelope<DishDto>>> AddDish([FromBody] DishUpsertRequest request)
    {
        // [ApiController] automatically checks the validation attributes of DishUpsertRequest
        // and answers 400 if the data is not valid, before reaching this point.
        var dish = WithImageUrl(await _menuContext.AddAsync(request));
        return CreatedAtAction(nameof(GetDishById), new { id = dish.Id }, Envelope.Ok(dish));
    }

    [HttpPut("dishes/{id:int}")]
    [Authorize(Roles = Roles.MenuManagement)]
    public async Task<ActionResult<Envelope<DishDto>>> UpdateDish(int id, [FromBody] DishUpsertRequest request)
    {
        return this.OkEnvelope(WithImageUrl(await _menuContext.UpdateAsync(id, request)));
    }

    [HttpDelete("dishes/{id:int}")]
    [Authorize(Roles = Roles.MenuManagement)]
    public async Task<ActionResult<Envelope>> DeleteDish(int id)
    {
        await _menuContext.DeleteAsync(id);
        return this.OkEnvelope();
    }

    [HttpGet("dishes/low-stock")]
    [Authorize(Roles = Roles.Kitchen)]
    public async Task<ActionResult<Envelope<List<DishDto>>>> GetLowStock([FromQuery] int? threshold = null)
    {
        var dishes = await _menuContext.GetLowStockDishesAsync(threshold);
        return this.OkEnvelope(dishes.Select(WithImageUrl).ToList());
    }

    /// <summary>
    /// Uploads an image for a dish. The response contains the name of the saved file,
    /// which is then sent in the ImageFileName field when adding / editing the dish.
    /// The size limit is checked twice: by the server, before reading the request
    /// (RequestSizeLimit, with a little room for the rest of the form), and exactly, on the file, in ImageFileValidator.
    /// </summary>
    [HttpPost("dishes/image")]
    [Authorize(Roles = Roles.MenuManagement)]
    [RequestSizeLimit(FileUploadRules.MaxFileSizeBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = FileUploadRules.MaxFileSizeBytes + 1024 * 1024)]
    public async Task<ActionResult<Envelope<ImageUploadResult>>> UploadDishImage(IFormFile? file)
    {
        var uploadedBy = User.FindFirstValue(ClaimTypes.Email) ?? "?";
        var storedName = await _imageUploadService.SaveDishImageAsync(file, uploadedBy);
        return this.OkEnvelope(new ImageUploadResult
        {
            FileName = storedName,
            Url = AbsoluteUrl($"{DishImages.FolderName}/{storedName}")
        });
    }

    // ---------------------------------------------------------------- images

    /// <summary>
    /// Uploaded images are served by the API (a different server than the Blazor site),
    /// so the site needs their full address, not a relative one.
    /// </summary>
    private DishDto WithImageUrl(DishDto dish)
    {
        if (DishImages.IsUploaded(dish.ImagePath))
            dish.ImagePath = AbsoluteUrl(dish.ImagePath);
        return dish;
    }

    private string AbsoluteUrl(string relativePath) =>
        $"{Request.Scheme}://{Request.Host}{Request.PathBase}/{relativePath}";
}
