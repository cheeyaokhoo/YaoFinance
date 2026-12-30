namespace Iris_project.Services;

public record ImageValidationResult(bool IsValid, string? Extension, string? ErrorMessage)
{
    public static ImageValidationResult Ok(string extension) => new(true, extension, null);

    public static ImageValidationResult Fail(string message) => new(false, null, message);
}

/// <summary>
/// 上传图片校验。
///
/// 必须同时检查扩展名和文件头（magic bytes）：
/// DeepSeek 官方文档明确说明图片格式「按实际文件内容判定，不看文件名或声明的 MIME type」，
/// 因此服务端必须使用同一判据，否则改了扩展名的文件会被本地放行、却被识别接口拒绝。
///
/// 注意：这里的 ErrorMessage 会直接显示给用户，必须使用英文。
/// </summary>
public static class ReceiptImageValidator
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;   // 10 MB

    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    public static async Task<ImageValidationResult> ValidateAsync(
        IFormFile? file, CancellationToken cancellationToken = default)
    {
        if (file is null)
            return ImageValidationResult.Fail("Please choose an image first.");

        if (file.Length == 0)
            return ImageValidationResult.Fail("That file is empty. Please choose another image.");

        if (file.Length > MaxFileSizeBytes)
            return ImageValidationResult.Fail("Images must be 10 MB or smaller. Please compress it and try again.");

        var header = new byte[12];
        await using (var stream = file.OpenReadStream())
        {
            var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
            if (read < 12)
                return ImageValidationResult.Fail("That image could not be read. Please try another one.");
        }

        var detected = DetectFormat(header);
        if (detected is null)
            return ImageValidationResult.Fail("Only JPEG, PNG and WebP images are supported.");

        // 扩展名谎报时仍以文件内容为准，但给出明确提示，避免用户困惑。
        var declared = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(declared) || file.FileName.IndexOfAny(['/', '\\', ':']) >= 0 || file.FileName.Length > 255
            || !AllowedExtensions.Contains(declared, StringComparer.OrdinalIgnoreCase) || !string.Equals(declared.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpg" : declared, detected, StringComparison.OrdinalIgnoreCase))
        {
            return ImageValidationResult.Fail("Invalid filename or extension. Please upload a JPEG, PNG or WebP image.");
        }

        return ImageValidationResult.Ok(detected);
    }

    /// <summary>按文件头判定真实格式；无法识别时返回 null。</summary>
    internal static string? DetectFormat(ReadOnlySpan<byte> header)
    {
        // JPEG: FF D8 FF
        if (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return ".jpg";

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
            && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
            return ".png";

        // WebP: "RIFF" .... "WEBP"
        if (header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
            && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
            return ".webp";

        return null;
    }

    /// <summary>把检测出的格式映射为发送给 AI 的 MIME 类型。</summary>
    public static string ToContentType(string extension) => extension switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "image/jpeg"
    };
}
