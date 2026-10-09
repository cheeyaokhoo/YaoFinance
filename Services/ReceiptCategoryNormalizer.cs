namespace Iris_project.Services;

/// <summary>
/// 把 AI 返回的分类归一到现有分类体系。
///
/// 为什么必须有这一步：
///   Budget 依赖 Category 的「字符串精确匹配」，并且有 (Year, Month, Category) 唯一索引。
///   如果 AI 返回 "food"、"餐饮" 或 "Food & Drink"，而库里是 "Food"，
///   预算页会静默裂成一堆孤立行 —— 属于无声的数据污染。
///
/// 因此这里做三件事：
///   1. 忽略大小写与首尾空白后匹配白名单
///   2. 含中日韩字符的结果一律视为不可信 —— DeepSeek 是中文优先模型，
///      有相当概率用中文回填分类，必须挡住
///   3. 匹配不上一律落到 "Other"，由用户在表单上自行修正
/// </summary>
public static class ReceiptCategoryNormalizer
{
    /// <summary>
    /// 归落到 "Other" 的目标值，同时也是白名单里必须存在的兜底项。
    /// </summary>
    public const string Fallback = "Other";

    /// <summary>
    /// 默认分类清单 —— 这里是唯一的定义处。
    /// _ExpenseForm 的 datalist 与归一化白名单都从这里取，避免两处各写一份而漂移。
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultCategories =
        ["Food", "Transport", "Shopping", "Entertainment", "Bills", "Other"];

    /// <summary>
    /// 合并「数据库中实际用过的分类」与默认清单。
    ///
    /// 这样表单选项与真实数据永远一致：例如历史数据里存在 "Bill"（单数），
    /// 它依然会出现在下拉里，不会因为不在默认清单就被悄悄丢掉；
    /// 同时归一化白名单也包含它，AI 返回 "Bill" 时不会再被降级成 "Other"。
    /// </summary>
    public static IReadOnlyList<string> BuildAllowedCategories(IEnumerable<string>? existing)
    {
        var result = new List<string>();

        if (existing is not null)
        {
            foreach (var value in existing)
            {
                var trimmed = value?.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed)
                    && !result.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
                    result.Add(trimmed);
            }
        }

        foreach (var value in DefaultCategories)
        {
            if (!result.Contains(value, StringComparer.OrdinalIgnoreCase))
                result.Add(value);
        }

        return result;
    }

    public static string Normalize(string? aiCategory, IReadOnlyList<string>? allowedCategories = null)
    {
        var allowed = allowedCategories is { Count: > 0 } ? allowedCategories : DefaultCategories;

        var trimmed = aiCategory?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) return Fallback;

        // 含中日韩字符 → 判定为模型用中文回答，不可信。
        if (ContainsCjk(trimmed)) return Fallback;

        foreach (var candidate in allowed)
        {
            if (string.Equals(candidate.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                return candidate.Trim();
        }

        return Fallback;
    }

    private static bool ContainsCjk(string value)
    {
        foreach (var c in value)
        {
            if (c is >= '\u4E00' and <= '\u9FFF'      // CJK 统一表意文字
                or >= '\u3400' and <= '\u4DBF'        // 扩展 A
                or >= '\u3040' and <= '\u30FF'        // 日文假名
                or >= '\uAC00' and <= '\uD7AF'        // 韩文谚文
                or >= '\uF900' and <= '\uFAFF')       // 兼容表意文字
                return true;
        }
        return false;
    }
}
