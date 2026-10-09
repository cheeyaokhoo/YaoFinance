using System.Security.Cryptography;

namespace Iris_project.Services;

/// <summary>
/// 收据图片的落盘与删除。
///
/// 设计要点：
///   · 文件名使用图片内容的 SHA-256 —— 天然防重名、防覆盖；
///     同一张图重复上传会复用同一个文件，因此不需要任何额外的去重逻辑。
///   · 按年月分子目录，避免几千个文件挤在同一层。
///   · 目录 wwwroot/uploads/ 已在 .gitignore 第 53 行被忽略，不会误提交。
/// </summary>
public class ReceiptImageStore(IWebHostEnvironment environment)
{
    private const string UploadFolderName = "uploads";

    /// <summary>把图片写入 uploads/{yyyy-MM}/{sha256}{ext}，返回可存入数据库的相对路径。</summary>
    public async Task<string> SaveAsync(byte[] imageBytes, string extension, CancellationToken cancellationToken = default)
    {
        var relativeDirectory = Path.Combine(UploadFolderName, DateTime.Today.ToString("yyyy-MM"));
        var absoluteDirectory = Path.Combine(WebRootPath, relativeDirectory);
        Directory.CreateDirectory(absoluteDirectory);

        var fileName = Convert.ToHexString(SHA256.HashData(imageBytes)).ToLowerInvariant() + extension;
        var absolutePath = Path.Combine(absoluteDirectory, fileName);

        // 内容相同即文件相同，无需重复写入。
        if (!File.Exists(absolutePath))
            await File.WriteAllBytesAsync(absolutePath, imageBytes, cancellationToken);

        return "/" + Path.Combine(relativeDirectory, fileName).Replace('\\', '/');
    }

    /// <summary>
    /// 删除图片。返回是否真的删除了文件。
    /// 路径穿越（../）会被拒绝 —— 只允许操作 uploads 目录内的文件。
    /// </summary>
    public bool TryDelete(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return false;

        var absolute = ResolveWithinUploads(relativePath);
        if (absolute is null || !File.Exists(absolute)) return false;

        try
        {
            File.Delete(absolute);
            return true;
        }
        catch (IOException)
        {
            // 文件被占用（例如看图工具还开着）。删除记录本身不应因此失败，
            // 最坏情况只是留下一个孤儿文件。
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// 校验并解析一个客户端回传的相对路径。
    /// 用于保存 Expense 前确认 ReceiptImagePath 确实指向 uploads 目录内的文件，
    /// 防止被篡改的表单字段把任意路径写进数据库。
    /// </summary>
    public bool IsValidStoredPath(string? relativePath)
    {
        var absolute = ResolveWithinUploads(relativePath);
        return absolute is not null && File.Exists(absolute);
    }

    /// <summary>文件是否存在。</summary>
    public bool Exists(string? relativePath)
    {
        var absolute = ResolveWithinUploads(relativePath);
        return absolute is not null && File.Exists(absolute);
    }

    /// <summary>
    /// 一次性解析收据路径：返回浏览器可用 URL，以及文件是否真实存在。
    ///
    /// 注意 Exists 与 Url 必须是同一次判断的结果 —— 只判断路径合法性是不够的，
    /// 否则图片被手动删除后，视图仍会渲染一个指向不存在文件的 &lt;img&gt;（坏图）。
    /// </summary>
    public (string? Url, bool Exists) Resolve(string? relativePath)
    {
        var absolute = ResolveWithinUploads(relativePath);
        if (absolute is null || !File.Exists(absolute)) return (null, false);

        return ("/" + relativePath!.Trim().TrimStart('/', '\\').Replace('\\', '/'), true);
    }

    private string? ResolveWithinUploads(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return null;

        var uploadsRoot = Path.GetFullPath(Path.Combine(WebRootPath, UploadFolderName));
        var candidate = Path.GetFullPath(
            Path.Combine(WebRootPath, relativePath.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar)));

        // 必须位于 uploads 目录内（含子目录），否则视为非法路径。
        var prefix = uploadsRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? candidate : null;
    }

    private string WebRootPath =>
        string.IsNullOrWhiteSpace(environment.WebRootPath)
            ? Path.Combine(environment.ContentRootPath, "wwwroot")
            : environment.WebRootPath;
}
