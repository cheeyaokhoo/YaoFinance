using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Iris_project.Models;

namespace Iris_project.Services;

/// <summary>
/// 基于 DeepSeek 视觉接口（deepseek-flash）的收据识别实现。
///
/// 关键约束（来自官方 Vision 文档）：
///   · 图片只能放在 user 消息里，放进 system / assistant 会返回 400
///   · content 必须是块数组，不是纯字符串
///   · 只有 deepseek-flash 支持视觉；deepseek-v4-pro 不支持
/// </summary>
public class DeepSeekReceiptAiService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<DeepSeekReceiptAiService> logger) : IReceiptAiService
{
    private const int MinimumYear = 2000;
    private const int MaxRawJsonChars = 4000;

    public async Task<ReceiptRecognitionResult> RecognizeAsync(
        byte[] imageBytes,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var settings = configuration.GetSection("DeepSeekApiSettings");
        var model = settings["Model"];
        if (string.IsNullOrWhiteSpace(model)) model = "deepseek-flash";

        var request = new VisionChatRequest
        {
            Model = model,
            Temperature = 0,
            MaxTokens = 800,
            Messages =
            [
                new VisionMessage
                {
                    Role = "user",
                    Content =
                    [
                        VisionContentBlock.FromText(ReceiptPrompt),
                        VisionContentBlock.FromImageDataUrl(contentType, Convert.ToBase64String(imageBytes))
                    ]
                }
            ]
        };

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "chat/completions", request, JsonOptions, cancellationToken);

            if (!response.IsSuccessStatusCode)
                return ReceiptRecognitionResult.Fail(DescribeHttpFailure(response.StatusCode));

            var payload = await response.Content.ReadFromJsonAsync<VisionChatResponse>(
                JsonOptions, cancellationToken);

            var content = payload?.Choices?.FirstOrDefault()?.Message?.Content;
            if (string.IsNullOrWhiteSpace(content))
                return ReceiptRecognitionResult.Fail("The AI returned no result. Please try again.");

            return ParseDraft(content);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 前端主动取消（用户离开页面或点击取消），不是错误。
            throw;
        }
        catch (OperationCanceledException)
        {
            // HttpClient.Timeout 触发。
            return ReceiptRecognitionResult.Fail("Scanning timed out. Please try again, or enter the expense manually.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception,
                "Call to the DeepSeek recognition API failed (BaseAddress={BaseAddress}).",
                httpClient.BaseAddress);
            return ReceiptRecognitionResult.Fail("Could not reach the scanning service. Check your connection and try again.");
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "Failed to parse the DeepSeek response.");
            return ReceiptRecognitionResult.Fail("The scanning service returned something unreadable. Please try again.");
        }
    }

    /// <summary>把模型返回的文本解析成草稿，并做基本可信度校验。</summary>
    private ReceiptRecognitionResult ParseDraft(string content)
    {
        var json = ExtractJsonObject(content);
        if (json is null)
        {
            logger.LogWarning("No JSON object found in the model response. First 500 chars: {Content}", Truncate(content, 500));
            return ReceiptRecognitionResult.Fail("Could not read any transaction details from this image. Try a clearer screenshot, or enter it manually.");
        }

        DeepSeekReceiptPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<DeepSeekReceiptPayload>(json, JsonOptions);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "The JSON returned by the model could not be deserialized: {Json}", Truncate(json, 500));
            return ReceiptRecognitionResult.Fail("The scan result was malformed. Please try again, or enter it manually.");
        }

        if (payload is null)
            return ReceiptRecognitionResult.Fail("The scan result was empty. Please try again, or enter it manually.");

        var draft = new ReceiptDraft
        {
            TransactionCount = payload.TransactionCount,
            Amount = ParseAmount(payload.Amount),
            Date = ParseDate(payload.Date),
            Merchant = Normalize(payload.Merchant),
            Category = Normalize(payload.Category),
            Confidence = Normalize(payload.Confidence),
            RawJson = Truncate(json, MaxRawJsonChars)
        };

        // 安全阀：只接受单笔截图。
        // 若模型在一张多笔截图中静默只取一笔，会造成无声漏账，因此必须硬拒绝。
        if (draft.TransactionCount != 1)
            return ReceiptRecognitionResult.Fail(
                draft.TransactionCount > 1
                    ? $"This screenshot contains about {draft.TransactionCount} transactions. Only one can be recorded at a time — please crop the image down to a single transaction and try again."
                    : "Could not confirm how many transactions are in this image. Try a clearer screenshot, or enter it manually.");

        if (draft.Amount is null or <= 0)
            return ReceiptRecognitionResult.Fail("Could not read the amount. Try a clearer screenshot, or enter it manually.");

        if (draft.Date is null)
            return ReceiptRecognitionResult.Fail("Could not read the date. Try a clearer screenshot, or enter it manually.");

        return ReceiptRecognitionResult.Ok(draft);
    }

    /// <summary>模型有时会把 JSON 包在 ``` 代码块或说明文字里，这里把对象抠出来。</summary>
    private static string? ExtractJsonObject(string content)
    {
        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        return start >= 0 && end > start ? content[start..(end + 1)] : null;
    }

    private static decimal? ParseAmount(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        // 去掉货币符号、千分位、空白；注意先去掉逗号再做小数解析。
        var cleaned = new string(raw.Where(c => char.IsDigit(c) || c == '.' || c == '-' || c == ',').ToArray())
            .Replace(",", string.Empty);

        return decimal.TryParse(cleaned, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static DateTime? ParseDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (!DateTime.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var value))
            return null;

        var date = value.Date;
        // 日期明显不合理时视为识别失败，交给用户手动填。
        if (date.Year < MinimumYear || date > DateTime.Today.AddDays(1)) return null;
        return date;
    }

    private static string? Normalize(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..max];

    private static string DescribeHttpFailure(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => "The scanning service rejected the API key. Check the User Secrets configuration.",
        HttpStatusCode.PaymentRequired => "The scanning service account has insufficient balance. Please top up first.",
        (HttpStatusCode)429 => "Too many scan requests. Please wait a moment and try again.",
        HttpStatusCode.BadRequest => "The scanning service could not process this image. Please use a JPEG, PNG or WebP screenshot.",
        _ => $"The scanning service returned an error ({(int)status}). Please try again later."
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>模型返回的原始结构，字段名与提示词中的约定一一对应。</summary>
    private sealed class DeepSeekReceiptPayload
    {
        public int TransactionCount { get; set; }
        public string? Amount { get; set; }
        public string? Date { get; set; }
        public string? Merchant { get; set; }
        public string? Category { get; set; }
        public string? Confidence { get; set; }
    }

    /// <summary>
    /// 识别提示词。
    ///
    /// 每一条约束都对应一个已识别的真实风险，改动前请先读注释：
    ///   · 单笔约束   → 防止多笔截图被静默取一笔造成漏账
    ///   · 禁止翻译   → DeepSeek 是中文优先模型，可能把 Merchant 翻成中文，
    ///                  而 Category 是 Budget 的唯一匹配键，中英混杂会污染数据
    ///   · 明确金额来源 → 截图里同时存在「交易金额」和「账户余额」，余额极易被误取
    /// </summary>
    private const string ReceiptPrompt = """
        你是记账助手，从一张收据或 TNG eWallet 交易截图中提取唯一的交易信息。
        只输出一个 JSON 对象，不要输出任何解释文字，不要使用 markdown 代码块。

        输出字段：
        {
          "transactionCount": 图片中可见的交易笔数（整数）,
          "amount": "这一笔交易的金额，只要数字，例如 \"12.34\"",
          "date": "交易日期，格式 yyyy-MM-dd",
          "merchant": "商家或收款方名称的原文",
          "category": "分类",
          "confidence": "high 或 medium 或 low"
        }

        严格遵守以下规则：

        1. 只处理只有一笔交易的图片。如果图片中出现多笔交易，必须把 transactionCount 设为实际笔数，
           并且绝不能只挑选其中一笔返回。不要为了凑成单笔而忽略其他交易。

        2. amount 必须是这一笔交易的金额。
           绝不要使用账户余额、可用余额、累计金额或页面顶部的总金额。

        3. merchant 必须逐字照抄图片中的原文，保持原语言，不要翻译，不要改写，不要补充。
           例如图片上写 "Tealive" 就返回 "Tealive"，不要返回中文。

        4. date 使用交易发生的日期，不是今天，也不是账单周期。

        5. category 必须从以下列表中选一个最接近的，并原样返回该英文单词：
           Food, Transport, Shopping, Entertainment, Bills, Other
           无法判断时返回 "Other"。

        6. 如果图片不是收据或交易记录，把 transactionCount 设为 0。
           如果某个字段看不清，对应值设为 null。
        """;
}
