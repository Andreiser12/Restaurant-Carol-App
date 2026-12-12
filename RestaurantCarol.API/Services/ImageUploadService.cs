using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Infrastructure.Logging;
using RestaurantCarol.Infrastructure.Security;

namespace RestaurantCarol.API.Services;

/// <summary>
/// Salveaza imaginile preparatelor incarcate de bucatar / manager in wwwroot/uploads,
/// de unde API-ul le serveste ca fisiere statice (ex: /uploads/upload-3f2a....png).
/// </summary>
public class ImageUploadService
{
    /// <summary>Numele fisierelor incarcate incep cu acest prefix (le deosebeste de imaginile din site).</summary>
    public const string FilePrefix = "upload-";

    public const string FolderName = "uploads";

    private readonly string _folder;
    private readonly ILogger _activityLog;

    public ImageUploadService(IWebHostEnvironment environment, ILoggerFactory loggerFactory)
    {
        _folder = Path.Combine(environment.ContentRootPath, "wwwroot", FolderName);
        _activityLog = loggerFactory.CreateLogger(ActivityLog.Category);
    }

    /// <returns>Numele sub care a fost salvat fisierul (ex: "upload-3f2a....png").</returns>
    public async Task<string> SaveDishImageAsync(IFormFile? file, string uploadedBy)
    {
        if (file is null)
            throw new ValidationBadRequestException("Alege un fisier.");

        // Citim doar primii octeti pentru verificarea semnaturii; fisierul intreg nu e inca in memorie.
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
            _activityLog.LogWarning("Fisier respins la incarcare: {User}, \"{FileName}\" ({Length} octeti): {Reason}",
                uploadedBy, file.FileName, file.Length, ex.Message);
            throw;
        }

        // Fisierul are cel mult 12 MB (verificat mai sus), deci poate fi citit in memorie.
        byte[] original;
        await using (var source = file.OpenReadStream())
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await source.CopyToAsync(buffer);
            original = buffer.ToArray();
        }

        // Numele original NU se foloseste niciodata (ar putea contine "..\" sau caractere speciale):
        // fisierul primeste un nume nou, aleator, cu extensia verificata mai sus.
        var storedName = $"{FilePrefix}{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(_folder, storedName);
        Directory.CreateDirectory(_folder);

        // Protectie steganografie: pe disc ajunge imaginea reconstruita din pixeli, nu fisierul primit.
        ImageSanitizeReport report;
        try
        {
            await using var target = new FileStream(path, FileMode.CreateNew);
            report = await ImageSanitizer.SanitizeAsync(original, extension, target);
        }
        catch (Exception ex)
        {
            File.Delete(path); // niciun fisier partial nu ramane in uploads, oricare ar fi eroarea
            if (ex is BadRequestException)
                _activityLog.LogWarning("Fisier respins la incarcare: {User}, \"{FileName}\": {Reason}", uploadedBy, file.FileName, ex.Message);
            throw;
        }

        if (report.Suspicious)
        {
            _activityLog.LogWarning(
                "Steganografie: din \"{FileName}\" ({User}) s-au eliminat {Trailing} octeti atasati dupa imagine si metadate: {Metadata}",
                file.FileName, uploadedBy, report.TrailingBytesRemoved, report.MetadataRemoved ? "da" : "nu");
        }

        _activityLog.LogInformation(
            "Imagine incarcata: {User}, \"{FileName}\" ({Original} octeti, {Width}x{Height}) curatata si salvata ca {StoredName} ({Clean} octeti)",
            uploadedBy, file.FileName, report.OriginalBytes, report.Width, report.Height, storedName, report.CleanBytes);
        return storedName;
    }
}
