namespace RestaurantCarol.Shared.Validation;

/// <summary>
/// Regulile pentru fisierele incarcate pe site (imaginile preparatelor).
/// Sunt aceleasi in browser (verificare rapida, inainte de trimitere) si pe server
/// (verificarea care conteaza: browserul poate fi ocolit, de exemplu cu Postman).
/// </summary>
public static class FileUploadRules
{
    /// <summary>Dimensiunea maxima a unui fisier: 12 MB.</summary>
    public const long MaxFileSizeBytes = 12 * 1024 * 1024;

    public const int MaxFileSizeMegabytes = 12;

    /// <summary>Extensiile acceptate (lista alba: orice altceva este respins).</summary>
    public static readonly IReadOnlyList<string> AllowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };

    /// <summary>Pentru atributul accept al campului de tip fisier din pagina.</summary>
    public static string AcceptAttribute => string.Join(",", AllowedExtensions);

    public static bool IsAllowedExtension(string fileName) =>
        AllowedExtensions.Contains(Path.GetExtension(fileName).ToLowerInvariant());
}
