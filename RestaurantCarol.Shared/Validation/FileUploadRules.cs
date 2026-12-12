namespace RestaurantCarol.Shared.Validation;

/// <summary>
/// The rules for files uploaded to the site (dish images).
/// They are the same in the browser (quick check, before sending) and on the server
/// (the check that matters: the browser can be bypassed, for example with Postman).
/// </summary>
public static class FileUploadRules
{
    /// <summary>The maximum size of a file: 12 MB.</summary>
    public const long MaxFileSizeBytes = 12 * 1024 * 1024;

    public const int MaxFileSizeMegabytes = 12;

    /// <summary>The accepted extensions (allow list: anything else is rejected).</summary>
    public static readonly IReadOnlyList<string> AllowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };

    /// <summary>For the accept attribute of the file input in the page.</summary>
    public static string AcceptAttribute => string.Join(",", AllowedExtensions);

    public static bool IsAllowedExtension(string fileName) =>
        AllowedExtensions.Contains(Path.GetExtension(fileName).ToLowerInvariant());
}
