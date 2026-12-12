using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Infrastructure.Logging;
using RestaurantCarol.Infrastructure.Security;

namespace RestaurantCarol.API.Services;

/// <summary>
/// Saves the dish images uploaded by the chef / manager in wwwroot/uploads,
/// from where the API serves them as static files (e.g. /uploads/upload-3f2a....png).
/// </summary>
public class ImageUploadService
{
    /// <summary>The names of uploaded files start with this prefix (it tells them apart from the site's images).</summary>
    public const string FilePrefix = "upload-";

    public const string FolderName = "uploads";

    private readonly string _folder;
    private readonly ILogger _activityLog;

    public ImageUploadService(IWebHostEnvironment environment, ILoggerFactory loggerFactory)
    {
        _folder = Path.Combine(environment.ContentRootPath, "wwwroot", FolderName);
        _activityLog = loggerFactory.CreateLogger(ActivityLog.Category);
    }

    /// <returns>The name the file was saved under (e.g. "upload-3f2a....png").</returns>
    public async Task<string> SaveDishImageAsync(IFormFile? file, string uploadedBy)
    {
        if (file is null)
            throw new ValidationBadRequestException("Choose a file.");

        // Only the first bytes are read to check the signature; the whole file is not in memory yet.
        var header = new byte[ImageFileValidator.HeaderLength];
        int read;
        await using (var peek = file.OpenReadStream())
        {
            read = await peek.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
        }

        string extension;
        try
        {
            extension = ImageFileValidator.Validate(file.FileName, file.Length, header.AsSpan(0, read));
        }
        catch (BadRequestException ex)
        {
            _activityLog.LogWarning("File rejected on upload: {User}, \"{FileName}\" ({Length} bytes): {Reason}",
                uploadedBy, file.FileName, file.Length, ex.Message);
            throw;
        }

        // The file has at most 12 MB (checked above), so it can be read into memory.
        byte[] original;
        await using (var source = file.OpenReadStream())
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await source.CopyToAsync(buffer);
            original = buffer.ToArray();
        }

        // The original name is NEVER used (it could contain "..\" or special characters):
        // the file gets a new random name, with the extension checked above.
        var storedName = $"{FilePrefix}{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(_folder, storedName);
        Directory.CreateDirectory(_folder);

        // Steganography protection: the image rebuilt from pixels is what reaches the disk, not the received file.
        ImageSanitizeReport report;
        try
        {
            await using var target = new FileStream(path, FileMode.CreateNew);
            report = await ImageSanitizer.SanitizeAsync(original, extension, target);
        }
        catch (Exception ex)
        {
            File.Delete(path); // no partial file stays in uploads, whatever the error
            if (ex is BadRequestException)
                _activityLog.LogWarning("File rejected on upload: {User}, \"{FileName}\": {Reason}", uploadedBy, file.FileName, ex.Message);
            throw;
        }

        if (report.Suspicious)
        {
            _activityLog.LogWarning(
                "Steganography: removed from \"{FileName}\" ({User}) {Trailing} bytes attached after the image; metadata removed: {Metadata}",
                file.FileName, uploadedBy, report.TrailingBytesRemoved, report.MetadataRemoved ? "yes" : "no");
        }

        _activityLog.LogInformation(
            "Image uploaded: {User}, \"{FileName}\" ({Original} bytes, {Width}x{Height}) cleaned and saved as {StoredName} ({Clean} bytes)",
            uploadedBy, file.FileName, report.OriginalBytes, report.Width, report.Height, storedName, report.CleanBytes);
        return storedName;
    }
}
