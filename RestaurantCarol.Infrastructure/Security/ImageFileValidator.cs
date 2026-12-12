using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Shared.Validation;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>
/// The checks of an uploaded file, before it is saved on the server:
///   1. it is not empty and has at most 12 MB;
///   2. the extension is on the allow list (.jpg, .jpeg, .png, .webp);
///   3. the content really is an image of the type announced by the extension: the first bytes
///      (the "signature" or "magic bytes") must match the format.
///      This way a program (.exe) or an HTML page renamed "photo.png" is rejected,
///      however "correct" the name looks.
/// </summary>
public static class ImageFileValidator
{
    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };
    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();
    private static readonly byte[] WebpSignature = "WEBP"u8.ToArray();

    /// <summary>How many bytes from the start of the file are needed to check the signature.</summary>
    public const int HeaderLength = 12;

    /// <summary>Throws <see cref="ValidationBadRequestException"/> if the file is not accepted.</summary>
    /// <returns>The normalized extension (lower case, ".jpeg" becomes ".jpg").</returns>
    public static string Validate(string fileName, long length, ReadOnlySpan<byte> header)
    {
        if (length <= 0)
            throw new ValidationBadRequestException("The file is empty.");

        if (length > FileUploadRules.MaxFileSizeBytes)
            throw new ValidationBadRequestException(
                $"The file has {length / (1024.0 * 1024.0):0.#} MB. The maximum allowed size is {FileUploadRules.MaxFileSizeMegabytes} MB.");

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!FileUploadRules.IsAllowedExtension(fileName))
            throw new ValidationBadRequestException(
                $"The file type \"{extension}\" is not allowed. Only these are accepted: {string.Join(", ", FileUploadRules.AllowedExtensions)}.");

        bool contentMatches = extension switch
        {
            ".png" => header.StartsWith(PngSignature),
            ".jpg" or ".jpeg" => header.StartsWith(JpegSignature),
            ".webp" => header.Length >= 12 && header[..4].SequenceEqual(RiffSignature) && header[8..12].SequenceEqual(WebpSignature),
            _ => false
        };

        if (!contentMatches)
            throw new ValidationBadRequestException(
                $"The file content is not a valid {extension} image.");

        return extension == ".jpeg" ? ".jpg" : extension;
    }
}
