using System.Globalization;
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

        var apiKey = settings["ApiKey"];
        var prompt = BuildPrompt(DateTime.Today);
        var base64 = Convert.ToBase64String(imageBytes);

        var request = new VisionChatRequest
        {
            Model = model,
            Temperature = 0,
            // deepseek-flash 默认开启 thinking 模式，推理过程也计入输出 token。
            // 给得太小（原为 800）会让推理吃光预算、content 返回空 —— 那正是
            // "The AI returned no result" 的典型成因，因此这里留足空间。
            MaxTokens = 4000,
            Messages =
            [
                new VisionMessage
                {
                    Role = "user",
                    Content =
                    [
                        VisionContentBlock.FromText(prompt),
                        VisionContentBlock.FromImageDataUrl(contentType, base64)
                    ]
                }
            ]
        };

        logger.LogInformation(
            "[Receipt] Request -> model={Model} contentType={ContentType} imageBytes={ImageBytes} base64Chars={Base64Chars} promptChars={PromptChars} maxTokens={MaxTokens} apiKeyConfigured={ApiKeyConfigured}",
            model, contentType, imageBytes.Length, base64.Length, prompt.Length, request.MaxTokens,
            !string.IsNullOrWhiteSpace(apiKey));

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "chat/completions", request, JsonOptions, cancellationToken);

            // 先取原始响应文本：出问题时唯一能看清真相的东西。
            var rawBody = await response.Content.ReadAsStringAsync(cancellationToken);

            logger.LogInformation(
                "[Receipt] Response <- HTTP {StatusCode} bodyChars={BodyChars}",
                (int)response.StatusCode, rawBody.Length);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("[Receipt] API error body: {Body}", Truncate(rawBody, 1000));
                return ReceiptRecognitionResult.Fail(DescribeHttpFailure(response.StatusCode));
            }

            VisionChatResponse? payload;
            try
            {
                payload = JsonSerializer.Deserialize<VisionChatResponse>(rawBody, JsonOptions);
            }
            catch (JsonException exception)
            {
                logger.LogError(exception, "[Receipt] Response was not valid JSON: {Body}", Truncate(rawBody, 1000));
                return ReceiptRecognitionResult.Fail("The scanning service returned something unreadable. Please try again.");
            }

            var choice = payload?.Choices?.FirstOrDefault();
            var content = choice?.Message?.Content;
            var reasoning = choice?.Message?.ReasoningContent;

            logger.LogInformation(
                "[Receipt] Parsed: choices={Choices} finishReason={FinishReason} contentChars={ContentChars} reasoningChars={ReasoningChars}",
                payload?.Choices?.Count ?? 0,
                choice?.FinishReason ?? "(none)",
                content?.Length ?? 0,
                reasoning?.Length ?? 0);

            if (string.IsNullOrWhiteSpace(content))
            {
                // 三种典型成因，日志里直接指出来，免得靠猜。
                var diagnosis = choice is null
                    ? "response contained no choices at all"
                    : string.Equals(choice.FinishReason, "length", StringComparison.OrdinalIgnoreCase)
                        ? "output was truncated by max_tokens (thinking mode likely consumed the budget)"
                        : !string.IsNullOrWhiteSpace(reasoning)
                            ? "model returned only reasoning_content and no final answer"
                            : "model returned an empty message content";

                logger.LogError(
                    "[Receipt] Empty content — {Diagnosis}. Full response body: {Body}",
                    diagnosis, Truncate(rawBody, 4000));

                return ReceiptRecognitionResult.Fail("The AI returned no result. Please try again.");
            }

            logger.LogInformation("[Receipt] Model content: {Content}", Truncate(content, 2000));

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

            // TLS 层握手失败（例如企业网络、代理、证书拦截）与普通断网表现不同，分开提示。
            var isTlsFailure = exception.InnerException is System.Security.Authentication.AuthenticationException
                               || exception.Message.Contains("SSL", StringComparison.OrdinalIgnoreCase);

            return ReceiptRecognitionResult.Fail(isTlsFailure
                ? "Could not establish a secure connection to the scanning service. This is usually a network, proxy or TLS configuration problem."
                : "Could not reach the scanning service. Check your connection and try again.");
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
            // 模型没给出笔数时按 1 处理：真正的安全阀是「明确多于一笔」，
            // 而不是「模型没提」——后者会误杀正常截图。
            TransactionCount = payload.TransactionCount is > 0 ? payload.TransactionCount.Value : 1,
            Amount = ParseAmount(payload.Amount),
            Date = ParseDate(payload.Date),
            Merchant = Normalize(payload.Merchant),
            Category = Normalize(payload.Category),
            Confidence = Normalize(payload.Confidence),
            RawJson = Truncate(json, MaxRawJsonChars)
        };

        // 安全阀：本项目只接受单笔截图。
        // 关键在"明确多于一笔"才拒绝 —— 模型在一张多笔截图中静默只取一笔会导致无声漏账，
        // 但如果只是没报告笔数，不应因此拒绝一张正常的截图。
        if (draft.TransactionCount is > 1)
            return ReceiptRecognitionResult.Fail(
                $"This screenshot contains about {draft.TransactionCount} transactions. Only one can be recorded at a time — please crop the image down to a single transaction and try again.");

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

    /// <summary>
    /// 解析日期，处理「日月歧义」。
    ///
    /// 背景：TNG 是马来西亚 App，日期是 日/月/年（如 11/10/2026 = 10月11日），
    /// 但 .NET 的 InvariantCulture 按 月/日 解析，会得到 11月10日 —— 比今天还晚，
    /// 于是被"未来日期"校验拒掉，整张图识别失败。
    ///
    /// 做法：先把明确的 ISO 形式（yyyy-MM-dd）处理掉；对歧义形式**优先按日在前**解析，
    /// 只有当"日在前"会落到未来时才退回"月在前"。
    /// 对马来西亚用户，"日在前"才是正确解释。
    /// </summary>
    private static DateTime? ParseDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var text = raw.Trim();

        // ISO 或「年在前」的形式没有歧义，直接解析。
        // 注意不能用 AssumeUniversal —— 那会按 UTC 换算，在 UTC+8 会整体偏移一天。
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var unambiguous)
            && StartsWithYear(text))
        {
            return Accept(unambiguous.Date);
        }

        // 形如 xx/yy/zzzz 的歧义形式：分别按「日在前」与「月在前」尝试。
        var dayFirst = TryParseWithDayFirst(text);
        var monthFirst = TryParseWithMonthFirst(text);

        // 优先日在前（马来西亚习惯）。
        if (dayFirst is not null && !IsBeyondTolerance(dayFirst.Value)) return dayFirst;
        if (monthFirst is not null && !IsBeyondTolerance(monthFirst.Value)) return monthFirst;

        // 两者都超前时，保留日在前的结果，交给调用方按"未来日期"拒绝。
        return dayFirst ?? monthFirst;
    }

    private static bool StartsWithYear(string text)
        => text.Length >= 4 && text[..4].All(char.IsDigit);

    private static DateTime? TryParseWithDayFirst(string text)
    {
        string[] formats =
        [
            "d/M/yyyy", "dd/MM/yyyy", "d-M-yyyy", "dd-MM-yyyy",
            "d/M/yyyy H:mm:ss", "dd/MM/yyyy H:mm:ss",
            "d/M/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm:ss",
            "d/M/yyyy H:mm", "dd/MM/yyyy H:mm"
        ];
        return DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var value) ? value.Date : null;
    }

    private static DateTime? TryParseWithMonthFirst(string text)
    {
        string[] formats =
        [
            "M/d/yyyy", "MM/dd/yyyy", "M-d-yyyy", "MM-dd-yyyy",
            "M/d/yyyy H:mm:ss", "MM/dd/yyyy H:mm:ss",
            "M/d/yyyy HH:mm:ss", "MM/dd/yyyy HH:mm:ss"
        ];
        return DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var value) ? value.Date : null;
    }

    /// <summary>日期是否明显超前（允许到明天，容纳时区差异）。</summary>
    private static bool IsBeyondTolerance(DateTime date) => date > DateTime.Today.AddDays(1);

    private static DateTime? Accept(DateTime date)
        => date.Year < MinimumYear || IsBeyondTolerance(date) ? null : date;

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
        /// <summary>
        /// 可空：模型经常漏掉这个字段。null 表示"没报告"，不等于"识别失败"。
        /// </summary>
        public int? TransactionCount { get; set; }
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
    ///   · 中文标签映射 → 截图界面本身是中文（交易类型 / 转账至 / 日期/时间），
    ///                    提示词若按英文收据写，模型找不到字段就会返回 transactionCount=0 而被误拒
    ///   · 三种截图结构 → 付款详情页 / 交易历史列表 / 纸质收据，字段位置完全不同
    ///   · 金额来源     → 截图里同时存在交易金额与钱包余额，余额极易被误取
    ///   · 输出一律英文 → 避免 Category 出现中文，它是 Budget 的唯一匹配键
    ///   · 商家可为空   → 转账、过路费等场景没有商家名，不应因此判定整张图识别失败
    /// </summary>
    /// <summary>
    /// 生成识别提示词，并把"今天"的日期注入进去。
    ///
    /// 为什么要告诉模型今天几号：截图里的日期是 日/月/年（如 11/10/2026 表示 10月11日），
    /// 模型若按美式 月/日 理解会得到 11月10日 —— 一个还没到的日子。
    /// 有了今天的日期，模型就能自己发现"这个解释不对"并纠正为 日/月/年。
    /// </summary>
    private static string BuildPrompt(DateTime today)
        => ReceiptPromptTemplate.Replace("{Today}", today.ToString("yyyy-MM-dd"))
                                .Replace("{TodayLong}", today.ToString("d MMMM yyyy", CultureInfo.InvariantCulture));

    private const string ReceiptPromptTemplate = """
        你是记账助手。从一张收据照片或 TNG eWallet 交易截图中提取唯一一笔交易的信息。
        只输出一个 JSON 对象，不要输出任何解释文字，不要使用 markdown 代码块。

        今天的日期是 {Today}（{TodayLong}）。

        输出字段：
        {
          "transactionCount": 图片中可见的交易笔数（整数）,
          "amount": "这一笔交易的金额，只要数字，例如 \"12.34\"",
          "date": "交易日期，格式 yyyy-MM-dd",
          "merchant": "商家或收款方名称；没有则 null",
          "category": "分类",
          "confidence": "high 或 medium 或 low"
        }

        【截图可能长什么样】
        界面可能是中文或英文，常见两种结构：

        A. TNG 付款/交易详情页（一屏只有一笔）。典型中文标签：
           交易类型 · 转账至 · 款项详情 · 付款方式 · 日期/时间 · 状态 · 交易编号
           金额显示在页面最上方，形如 "-RM30.00" 或 "RM2.00"，取绝对值。
           对应英文标签：Transaction Type · Transfer To · Details · Payment Method ·
           Date/Time · Status · Transaction ID

        B. 交易历史列表（一屏可能有好几笔）。此时必须数清楚有几笔。

        也可能是普通纸质收据或手写单据。

        【严格遵守以下规则】

        1. 只处理只有一笔交易的图片。若图片中出现多笔交易，必须把 transactionCount 设为实际笔数，
           绝不能只挑选其中一笔返回，也不要为了凑成单笔而忽略其他交易。

        2. amount 必须是这一笔交易的金额（取绝对值，不要负号）。
           绝不要使用钱包余额、可用余额、累计金额，也不要用页面底部的其他金额。

        3. date 使用这一笔交易发生的日期（"日期/时间" 那一行），不是今天，也不是账单周期。
           注意：截图里的日期是 **日/月/年**（马来西亚格式），不是美式的 月/日/年。
           例如 "11/10/2026" 表示 2026 年 10 月 11 日，要输出 "2026-10-11"。
           如果按 月/日 理解会得到一个晚于今天的日期，那就是读错了，请改用 日/月 重新理解。

        4. category 必须从以下列表中选一个最接近的，并原样返回该英文单词：
           Food, Transport, Shopping, Entertainment, Bills, Other
           参考：过路费、停车费、车票 → Transport；餐饮 → Food；水电网络账单 → Bills；无法判断 → Other。

        5. merchant 的取值方式：
           - 转账给个人 → 用收款人姓名，逐字保留原文，不要翻译
           - 有商家名称的消费 → 用商家名称，逐字保留原文，不要翻译
           - 高速收费站、过路费、停车费、交通罚款这类没有商家名的 → 用收费站或停车场的地点名（取 "实际-入口" 或 "实际-出口" 的值，两者通常相同）
           - 绝不要把这些当作商家名：金额、余额、卡号、流水号、钱包参考号、交易编号、状态、"电子钱包余额"、"成功"、"Fare Usage"、"Barrier"、"Open System"、任何超过 12 位的纯数字
           - 不要用 "转账"、"资金转账"、"电子钱包余额"、"成功" 这类交易属性当商家名

        6. merchant 和 category 这两个字段的值必须只用英文。除人名、商家名这类专有名词外，
           不要返回中文字符。

        7. 如果图片不是收据或交易记录，把 transactionCount 设为 0。
           如果某个字段看不清，对应值设为 null。但只有金额和日期是必需的 ——
           商家名看不清时返回 null 即可，不要因此放弃整张图。
        """;
}
