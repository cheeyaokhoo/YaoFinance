using System.Text.Json.Serialization;

namespace Iris_project.Models;

// ─────────────────────────────────────────────────────────────────────────────
// DeepSeek 视觉接口专属 DTO。
//
// 刻意与业务模型分开：将来若要换成 Gemini / OpenAI，只需替换
// IReceiptAiService 的实现和本文件，业务层与页面层不受影响。
//
// 两个来自官方 Vision 文档的硬性约束（违反会直接失败）：
//   1. 图片只能出现在 user 消息中；放进 system / assistant 消息会返回 400。
//   2. 必须使用 deepseek-flash —— deepseek-v4-pro 不支持视觉输入。
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>视觉请求中 content 是一个块数组，而不是纯字符串。</summary>
public class VisionContentBlock
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("text")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; set; }

    [JsonPropertyName("image_url")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VisionImageUrl? ImageUrl { get; set; }

    public static VisionContentBlock FromText(string text) => new() { Type = "text", Text = text };

    public static VisionContentBlock FromImageDataUrl(string contentType, string base64)
        => new() { Type = "image_url", ImageUrl = new VisionImageUrl { Url = $"data:{contentType};base64,{base64}" } };
}

public class VisionImageUrl
{
    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// low / high / original / auto。
    /// 刻意保持为 null 以沿用服务端默认（约 1300x1300）：
    /// 截图里是密集小字，detail=low 会缩到 512x512 直接糊掉，
    /// 而每张图的 token 上限固定为 1024，用默认画质并不会更贵。
    /// </summary>
    [JsonPropertyName("detail")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Detail { get; set; }
}

public class VisionMessage
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = "user";

    [JsonPropertyName("content")]
    public List<VisionContentBlock> Content { get; set; } = [];
}

public class VisionChatRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("messages")]
    public List<VisionMessage> Messages { get; set; } = [];

    [JsonPropertyName("stream")]
    public bool Stream { get; set; }

    [JsonPropertyName("temperature")]
    public double Temperature { get; set; }

    [JsonPropertyName("max_tokens")]
    public int MaxTokens { get; set; } = 800;
}

public class VisionChatResponse
{
    [JsonPropertyName("choices")]
    public List<VisionChoice>? Choices { get; set; }
}

public class VisionChoice
{
    [JsonPropertyName("message")]
    public VisionResponseMessage? Message { get; set; }

    [JsonPropertyName("finish_reason")]
    public string? FinishReason { get; set; }
}

public class VisionResponseMessage
{
    /// <summary>最终回答。thinking 模式下的推理过程在 reasoning_content，这里刻意忽略。</summary>
    [JsonPropertyName("content")]
    public string? Content { get; set; }

    /// <summary>
    /// thinking 模式的推理过程。
    /// 正常应被忽略；但如果它非空而 content 为空，说明输出 token 全被推理吃掉，
    /// 导致没有最终答案 —— 这是 "AI returned no result" 最可能的原因。
    /// </summary>
    [JsonPropertyName("reasoning_content")]
    public string? ReasoningContent { get; set; }
}
