using Iris_project.Data;
using Iris_project.Models;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Expenses;

public class CreateModel(
    FinanceDbContext db,
    IReceiptAiService receiptAi,
    ReceiptImageStore imageStore,
    ILogger<CreateModel> logger) : PageModel
{
    private const int MaxRecognizedPathLength = 300;

    [BindProperty] public Expense Expense { get; set; } = new();

    /// <summary>
    /// 识别成功后由前端回填的图片路径。
    /// 刻意与 Expense 分开绑定：Expense 是 [BindProperty]，若直接绑 ReceiptImagePath /
    /// AiProcessed 就等于允许客户端伪造来源标记。这里单独接住，再在 OnPostAsync 中校验。
    /// </summary>
    [BindProperty] public string? RecognizedImagePath { get; set; }

    // 注意：_ExpenseForm 依赖 ViewData["Accounts"] 与 ViewData["Categories"]，
    // 页面渲染前必须加载，否则会抛 NullReferenceException。
    public Task OnGetAsync() => LoadLookupsAsync();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await db.Accounts.AnyAsync(account => account.Id == Expense.AccountId && account.IsActive))
            ModelState.AddModelError("Expense.AccountId", "Select an active account.");
        if (!ModelState.IsValid) { await LoadLookupsAsync(); return Page(); }

        Expense.Type = "Expense";

        // 来源字段一律由服务端决定，不接受客户端直接赋值。
        // 只有路径确实指向 uploads 目录内的真实文件时才采信。
        var recognizedPath = RecognizedImagePath?.Trim();
        var fromRecognition = !string.IsNullOrWhiteSpace(recognizedPath)
                              && recognizedPath.Length <= MaxRecognizedPathLength
                              && imageStore.IsValidStoredPath(recognizedPath);

        Expense.ReceiptImagePath = fromRecognition ? recognizedPath : null;
        Expense.AiProcessed = fromRecognition;

        db.Expenses.Add(Expense);
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }

    /// <summary>
    /// 从上传的截图中识别账单信息。
    ///
    /// 本处理器只负责「识别 + 回填」，绝不写入数据库 ——
    /// AI 只识别，必须经用户在表单上确认后由 OnPostAsync 保存。
    /// </summary>
    public async Task<IActionResult> OnPostRecognizeAsync(IFormFile? image, CancellationToken cancellationToken)
    {
        var validation = await ReceiptImageValidator.ValidateAsync(image, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.ErrorMessage });

        var bytes = await ReadAllBytesAsync(image!, cancellationToken);
        var extension = validation.Extension!;

        // 先落盘：文件名是内容哈希，因此重复识别同一张图不会产生多余文件。
        string storedPath;
        try
        {
            storedPath = await imageStore.SaveAsync(bytes, extension, cancellationToken);
        }
        catch (IOException exception)
        {
            logger.LogError(exception, "Failed to save the receipt image.");
            return StatusCode(500, new { error = "Could not save the image. Please try again." });
        }

        var recognition = await receiptAi.RecognizeAsync(
            bytes, ReceiptImageValidator.ToContentType(extension), cancellationToken);

        // 识别失败时删除刚落盘的文件，避免残留无用图片。
        if (!recognition.Success || recognition.Draft is null)
        {
            imageStore.TryDelete(storedPath);
            return StatusCode(422, new { error = recognition.ErrorMessage ?? "Scanning failed. Please try again." });
        }

        var draft = recognition.Draft;

        if (draft.TransactionCount != 1)
        {
            imageStore.TryDelete(storedPath);
            return StatusCode(422, new
            {
                error = draft.TransactionCount > 1
                    ? $"Detected about {draft.TransactionCount} transactions. Only one can be recorded at a time — please crop the image down to a single transaction and try again."
                    : "Could not confirm how many transactions are in this image. Please try a clearer screenshot."
            });
        }

        var category = ReceiptCategoryNormalizer.Normalize(draft.Category, await BuildAllowedCategoriesAsync());

        return new JsonResult(new
        {
            imagePath = storedPath,
            amount = draft.Amount,
            date = draft.Date?.ToString("yyyy-MM-dd"),
            merchant = draft.Merchant,
            category,
            confidence = draft.Confidence
        });
    }

    private static async Task<byte[]> ReadAllBytesAsync(IFormFile file, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await using (var stream = file.OpenReadStream())
            await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    private async Task LoadLookupsAsync()
    {
        ViewData["Accounts"] = await db.Accounts.AsNoTracking()
            .Where(account => account.IsActive).OrderBy(account => account.Name).ToListAsync();

        ViewData["Categories"] = await BuildAllowedCategoriesAsync();
    }

    private async Task<IReadOnlyList<string>> BuildAllowedCategoriesAsync() =>
        ReceiptCategoryNormalizer.BuildAllowedCategories(
            await db.Expenses.AsNoTracking().Select(expense => expense.Category).Distinct().ToListAsync());
}
