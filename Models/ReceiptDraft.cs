namespace Iris_project.Models;

/// <summary>
/// AI 从一张收据 / TNG 截图中识别出的草稿。
/// 只用于回填表单，永远不直接写入数据库 —— 必须经用户确认后由现有 Expense 流程保存。
/// </summary>
public class ReceiptDraft
{
    /// <summary>
    /// 安全阀：图片中识别到的交易笔数。
    /// 本项目只接受单笔截图，调用方必须拒绝任何不等于 1 的结果，
    /// 否则模型可能在一张多笔截图中静默只取一笔，造成无声漏账。
    /// </summary>
    public int TransactionCount { get; set; }

    public decimal? Amount { get; set; }

    public DateTime? Date { get; set; }

    /// <summary>商家名，必须与截图原文逐字一致，不做翻译。</summary>
    public string? Merchant { get; set; }

    /// <summary>AI 给出的分类原值，未经归一化。归一化由 ReceiptCategoryNormalizer 负责。</summary>
    public string? Category { get; set; }

    /// <summary>high / medium / low，用于提示用户重点复核。</summary>
    public string? Confidence { get; set; }

    /// <summary>模型返回的原始 JSON 片段，仅用于排错，不展示给用户。</summary>
    public string? RawJson { get; set; }
}

/// <summary>识别结果包装，区分「识别成功」与「识别失败 / 需要拒绝」。</summary>
public record ReceiptRecognitionResult(bool Success, ReceiptDraft? Draft, string? ErrorMessage)
{
    public static ReceiptRecognitionResult Ok(ReceiptDraft draft) => new(true, draft, null);

    public static ReceiptRecognitionResult Fail(string message) => new(false, null, message);
}
