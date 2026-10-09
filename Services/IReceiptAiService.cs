using Iris_project.Models;

namespace Iris_project.Services;

/// <summary>
/// 收据 / 截图识别服务。
///
/// 刻意保持为「纯」接口：不接受数据库状态、不认识 Expense、不写库。
/// 目的只有一个 —— 把 AI 供应商与业务逻辑彻底分开。
/// 将来换成 Gemini / OpenAI 时，只需替换实现，页面层与业务层零改动。
/// </summary>
public interface IReceiptAiService
{
    /// <summary>
    /// 从一张单笔收据 / TNG 截图中提取结构化数据。
    /// 识别失败（超时、额度不足、图片无法识别等）通过
    /// <see cref="ReceiptRecognitionResult.ErrorMessage"/> 返回，不抛异常。
    /// </summary>
    Task<ReceiptRecognitionResult> RecognizeAsync(
        byte[] imageBytes,
        string contentType,
        CancellationToken cancellationToken = default);
}
