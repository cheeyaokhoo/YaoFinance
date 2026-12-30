using System.Text.RegularExpressions;

namespace Iris_project.Services;

public class ReceiptImageStore(IWebHostEnvironment environment)
{
    private readonly string root = Path.Combine(environment.ContentRootPath, "App_Data", "receipts");

    public async Task<string> SaveAsync(byte[] bytes, string extension, CancellationToken cancellationToken = default)
    {
        if (bytes.LongLength is < 12 or > ReceiptImageValidator.MaxFileSizeBytes ||
            ReceiptImageValidator.DetectFormat(bytes) != extension)
            throw new InvalidDataException();

        Directory.CreateDirectory(root);
        var name = Guid.NewGuid().ToString("N") + extension;
        await using var file = new FileStream(Path.Combine(root, name), FileMode.CreateNew, FileAccess.Write);
        await file.WriteAsync(bytes, cancellationToken);
        return "/Receipts/" + name;
    }

    public string? Find(string? path)
    {
        if (path == null || !Regex.IsMatch(path, @"\A/Receipts/[a-f0-9]{32}\.(jpg|png|webp)\z")) return null;
        var file = new FileInfo(Path.Combine(root, Path.GetFileName(path)));
        return file.Exists && !file.Attributes.HasFlag(FileAttributes.ReparsePoint) ? file.FullName : null;
    }

    public bool Exists(string? path) => Find(path) != null;
    public bool IsValidStoredPath(string? path) => Exists(path);
    public (string? Url, bool Exists) Resolve(string? path) => Exists(path) ? (path, true) : (null, false);
}
