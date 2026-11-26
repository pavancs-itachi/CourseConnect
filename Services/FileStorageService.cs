namespace CourseConnect.Services;

public enum UploadKind { Image, LessonMaterial, Submission }

public class FileSaveResult
{
    public bool Success { get; set; }
    public string Error { get; set; }
    /// <summary>Images: "/uploads/images/x.png" (public). Others: "materials/x.pdf" or "submissions/x.pdf" (private).</summary>
    public string StoredPath { get; set; }

    public static FileSaveResult Fail(string error) => new() { Success = false, Error = error };
    public static FileSaveResult Ok(string path) => new() { Success = true, StoredPath = path };
}

public interface IFileStorageService
{
    Task<FileSaveResult> SaveAsync(IFormFile file, UploadKind kind);
    /// <summary>Resolves a private relative path to a physical path, or null if it is invalid / unsafe.</summary>
    string GetPrivateFullPath(string storedPath);
    string GetContentType(string fileName);
    void Delete(string storedPath);
}

/// <summary>
/// Validates (extension allow-list, MIME type, size, file name, magic bytes) and stores uploads.
/// Public images go to wwwroot/uploads/images. Everything else goes to App_Data (outside wwwroot) and is
/// only reachable through authorised controller actions.
/// </summary>
public class FileStorageService : IFileStorageService
{
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _config;
    private readonly ILogger<FileStorageService> _logger;

    private static readonly Dictionary<string, string[]> MimeByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = new[] { "image/jpeg" },
        [".jpeg"] = new[] { "image/jpeg" },
        [".png"] = new[] { "image/png" },
        [".gif"] = new[] { "image/gif" },
        [".webp"] = new[] { "image/webp" },
        [".pdf"] = new[] { "application/pdf" },
        [".txt"] = new[] { "text/plain" },
        [".doc"] = new[] { "application/msword" },
        [".docx"] = new[] { "application/vnd.openxmlformats-officedocument.wordprocessingml.document" },
        [".ppt"] = new[] { "application/vnd.ms-powerpoint" },
        [".pptx"] = new[] { "application/vnd.openxmlformats-officedocument.presentationml.presentation" },
        [".xls"] = new[] { "application/vnd.ms-excel" },
        [".xlsx"] = new[] { "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
        [".zip"] = new[] { "application/zip", "application/x-zip-compressed", "application/x-zip" },
    };

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

    private static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".txt", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".zip", ".jpg", ".jpeg", ".png" };

    // Rejected anywhere in the file name, so "report.exe.pdf" is refused too.
    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "exe", "dll", "bat", "cmd", "com", "msi", "scr", "ps1", "psm1", "sh", "bash", "js", "mjs", "vbs", "vbe", "wsf",
        "jar", "php", "asp", "aspx", "cshtml", "razor", "html", "htm", "svg", "hta", "lnk", "reg", "apk", "py", "rb", "pl"
    };

    private static readonly string[] PrivateFolders = { "materials", "submissions" };

    public FileStorageService(IWebHostEnvironment env, IConfiguration config, ILogger<FileStorageService> logger)
    {
        _env = env;
        _config = config;
        _logger = logger;
    }

    public async Task<FileSaveResult> SaveAsync(IFormFile file, UploadKind kind)
    {
        if (file == null || file.Length == 0) return FileSaveResult.Fail("Please choose a file to upload.");

        long maxBytes = kind == UploadKind.Image
            ? _config.GetValue("Uploads:MaxImageMB", 2) * 1024L * 1024L
            : _config.GetValue("Uploads:MaxDocumentMB", 10) * 1024L * 1024L;
        if (file.Length > maxBytes)
            return FileSaveResult.Fail($"The file is too large. Maximum allowed size is {maxBytes / (1024 * 1024)} MB.");

        var name = Path.GetFileName(file.FileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 150 ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Any(char.IsControl))
            return FileSaveResult.Fail("The file name is not valid.");

        var segments = name.Split('.');
        if (segments.Length < 2) return FileSaveResult.Fail("The file must have an extension.");
        if (segments.Skip(1).Any(s => BlockedExtensions.Contains(s)))
            return FileSaveResult.Fail("This file type is not allowed.");

        var ext = Path.GetExtension(name).ToLowerInvariant();
        var allowed = kind == UploadKind.Image ? ImageExtensions : DocumentExtensions;
        if (!allowed.Contains(ext))
            return FileSaveResult.Fail("Allowed file types: " + string.Join(", ", allowed.OrderBy(x => x)) + ".");

        if (!MimeByExtension.TryGetValue(ext, out var mimes) ||
            !mimes.Contains(file.ContentType ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            return FileSaveResult.Fail("The file content type does not match its extension.");

        if (!await HasValidSignatureAsync(file, ext))
            return FileSaveResult.Fail("The file content does not match its extension.");

        var storedName = Guid.NewGuid().ToString("N") + ext;
        string physicalFolder, storedPath;

        if (kind == UploadKind.Image)
        {
            physicalFolder = Path.Combine(_env.WebRootPath, "uploads", "images");
            storedPath = "/uploads/images/" + storedName;
        }
        else
        {
            var sub = kind == UploadKind.Submission ? "submissions" : "materials";
            physicalFolder = Path.Combine(_env.ContentRootPath, "App_Data", sub);
            storedPath = sub + "/" + storedName;
        }

        Directory.CreateDirectory(physicalFolder);
        var fullPath = Path.Combine(physicalFolder, storedName);
        await using (var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write))
        {
            await file.CopyToAsync(stream);
        }

        _logger.LogInformation("Stored upload {Path} ({Bytes} bytes)", storedPath, file.Length);
        return FileSaveResult.Ok(storedPath);
    }

    public string GetPrivateFullPath(string storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath) || storedPath.StartsWith("/") || storedPath.Contains("..") ||
            storedPath.Contains('\\') || storedPath.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            return null;

        var parts = storedPath.Split('/');
        if (parts.Length != 2 || !PrivateFolders.Contains(parts[0])) return null;

        var root = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "App_Data"));
        var full = Path.GetFullPath(Path.Combine(root, parts[0], parts[1]));
        return full.StartsWith(root, StringComparison.Ordinal) && File.Exists(full) ? full : null;
    }

    public string GetContentType(string fileName)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty);
        return MimeByExtension.TryGetValue(ext, out var m) ? m[0] : "application/octet-stream";
    }

    public void Delete(string storedPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(storedPath)) return;
            string full = null;
            if (storedPath.StartsWith("/uploads/images/"))
            {
                var name = Path.GetFileName(storedPath);
                full = Path.Combine(_env.WebRootPath, "uploads", "images", name);
            }
            else
            {
                full = GetPrivateFullPath(storedPath);
            }
            if (full != null && File.Exists(full)) File.Delete(full);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not delete file {Path}", storedPath);
        }
    }

    private static async Task<bool> HasValidSignatureAsync(IFormFile file, string ext)
    {
        var buf = new byte[4096];
        int read;
        await using (var s = file.OpenReadStream())
        {
            read = await s.ReadAsync(buf, 0, buf.Length);
        }
        if (read < 4 && ext != ".txt") return false;

        bool Starts(params byte[] sig) => read >= sig.Length && buf.Take(sig.Length).SequenceEqual(sig);

        switch (ext)
        {
            case ".pdf": return Starts(0x25, 0x50, 0x44, 0x46);
            case ".png": return Starts(0x89, 0x50, 0x4E, 0x47);
            case ".jpg":
            case ".jpeg": return Starts(0xFF, 0xD8, 0xFF);
            case ".gif": return Starts(0x47, 0x49, 0x46, 0x38);
            case ".webp": return read >= 12 && Starts(0x52, 0x49, 0x46, 0x46) && buf[8] == 0x57 && buf[9] == 0x45 && buf[10] == 0x42 && buf[11] == 0x50;
            case ".docx":
            case ".pptx":
            case ".xlsx":
            case ".zip": return Starts(0x50, 0x4B, 0x03, 0x04);
            case ".doc":
            case ".ppt":
            case ".xls": return Starts(0xD0, 0xCF, 0x11, 0xE0);
            case ".txt": return !buf.Take(read).Contains((byte)0);
            default: return false;
        }
    }
}
