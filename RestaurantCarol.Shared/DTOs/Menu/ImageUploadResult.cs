namespace RestaurantCarol.Shared.DTOs.Menu;

public class ImageUploadResult
{
    /// <summary>Numele fisierului salvat pe server; se pune in DishUpsertRequest.ImageFileName.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>Adresa completa a imaginii, pentru previzualizare.</summary>
    public string Url { get; set; } = string.Empty;
}
