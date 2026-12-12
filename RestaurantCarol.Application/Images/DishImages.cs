using System.Diagnostics.CodeAnalysis;

namespace RestaurantCarol.Application.Images;

/// <summary>
/// Where the dish images uploaded by the chef / manager live: wwwroot/uploads on the API server,
/// served at /uploads/... (the images that come with the site live in its images folder).
/// </summary>
public static class DishImages
{
    /// <summary>The names of uploaded files start with this prefix (it tells them apart from the site's images).</summary>
    public const string FilePrefix = "upload-";

    public const string FolderName = "uploads";

    /// <summary>The path stored for a dish: "uploads/upload-....png" for uploaded images, "images/...png" for the site's.</summary>
    public static string? ToImagePath(string? fileName) =>
        string.IsNullOrWhiteSpace(fileName) ? null
            : fileName.StartsWith(FilePrefix, StringComparison.OrdinalIgnoreCase)
                ? $"{FolderName}/{fileName}"
                : "images/" + fileName;

    /// <summary>True for an image uploaded to the API server (its address must be made absolute for the site).</summary>
    public static bool IsUploaded([NotNullWhen(true)] string? imagePath) =>
        imagePath?.StartsWith(FolderName + "/", StringComparison.OrdinalIgnoreCase) == true;
}
