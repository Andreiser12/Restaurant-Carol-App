using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Shared.Validation;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// Verificarile unui fisier incarcat, inainte de a fi salvat pe server:
///   1. nu este gol si are cel mult 12 MB;
///   2. extensia este in lista alba (.jpg, .jpeg, .png, .webp);
///   3. continutul chiar este o imagine de tipul anuntat de extensie: primii octeti
///      ("semnatura" sau "magic bytes") trebuie sa corespunda formatului.
///      Astfel un program (.exe) sau o pagina HTML redenumite "poza.png" sunt respinse,
///      oricat de "corect" ar arata numele.
/// </summary>
public static class ImageFileValidator
{
    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };
    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();
    private static readonly byte[] WebpSignature = "WEBP"u8.ToArray();

    /// <summary>Cati octeti de la inceputul fisierului sunt necesari pentru verificarea semnaturii.</summary>
    public const int HeaderLength = 12;

    /// <summary>Arunca <see cref="ValidationBadRequestException"/> daca fisierul nu este acceptat.</summary>
    /// <returns>Extensia normalizata (litere mici, ".jpeg" devine ".jpg").</returns>
    public static string Validate(string fileName, long length, ReadOnlySpan<byte> header)
    {
        if (length <= 0)
            throw new ValidationBadRequestException("Fisierul este gol.");

        if (length > FileUploadRules.MaxFileSizeBytes)
            throw new ValidationBadRequestException(
                $"Fisierul are {length / (1024.0 * 1024.0):0.#} MB. Dimensiunea maxima permisa este {FileUploadRules.MaxFileSizeMegabytes} MB.");

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!FileUploadRules.IsAllowedExtension(fileName))
            throw new ValidationBadRequestException(
                $"Tipul de fisier \"{extension}\" nu este permis. Sunt acceptate doar: {string.Join(", ", FileUploadRules.AllowedExtensions)}.");

        bool contentMatches = extension switch
        {
            ".png" => header.StartsWith(PngSignature),
            ".jpg" or ".jpeg" => header.StartsWith(JpegSignature),
            ".webp" => header.Length >= 12 && header[..4].SequenceEqual(RiffSignature) && header[8..12].SequenceEqual(WebpSignature),
            _ => false
        };

        if (!contentMatches)
            throw new ValidationBadRequestException(
                $"Continutul fisierului nu este o imagine {extension} valida.");

        return extension == ".jpeg" ? ".jpg" : extension;
    }
}
