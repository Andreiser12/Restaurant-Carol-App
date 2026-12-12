namespace RestaurantCarol.Shared.DTOs.Menu;

public class ImageUploadResult
{
    /// <summary>The name of the file saved on the server; it goes into DishUpsertRequest.ImageFileName.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>The full address of the image, for preview.</summary>
    public string Url { get; set; } = string.Empty;
}
