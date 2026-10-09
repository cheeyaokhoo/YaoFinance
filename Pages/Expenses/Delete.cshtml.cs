using Iris_project.Data;
using Iris_project.Models;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.Expenses;

public class DeleteModel(
    FinanceDbContext db,
    ReceiptImageStore imageStore,
    ILogger<DeleteModel> logger) : PageModel
{
    [BindProperty] public Expense Expense { get; set; } = new();

    /// <summary>收据图片的浏览器可用 URL；无收据或文件已被删除时为 null。</summary>
    public string? ReceiptImageUrl { get; private set; }

    /// <summary>数据库里有收据路径但文件已不在（用户此前手动删了图片）。</summary>
    public bool ReceiptImageMissing { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var item = await db.Expenses.FindAsync(id);
        if (item is null) return NotFound();
        Expense = item;
        ResolveReceipt();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var item = await db.Expenses.FindAsync(id);
        if (item is not null)
        {
            var receiptPath = item.ReceiptImagePath;

            // 先提交数据库删除，再清理图片文件。
            // 顺序很重要：如果先删文件而数据库保存失败，记录就会指向一个不存在的图片；
            // 反过来最坏情况只是留下一个孤儿文件，界面上已不会再引用它。
            db.Expenses.Remove(item);
            await db.SaveChangesAsync();

            DeleteReceiptFile(receiptPath);
        }
        return RedirectToPage("Index");
    }

    /// <summary>
    /// 删除收据图片。失败不阻断删除流程 —— 记录已经删掉了，
    /// 这里最坏只是留下一个孤儿文件。
    /// </summary>
    private void DeleteReceiptFile(string? receiptPath)
    {
        if (string.IsNullOrWhiteSpace(receiptPath)) return;

        if (imageStore.TryDelete(receiptPath))
        {
            logger.LogInformation("Deleted receipt image {ReceiptPath} together with its expense.", receiptPath);
        }
        else
        {
            logger.LogWarning(
                "Could not delete receipt image {ReceiptPath} (already gone, or the file is locked).",
                receiptPath);
        }
    }

    private void ResolveReceipt()
    {
        var (url, exists) = imageStore.Resolve(Expense.ReceiptImagePath);
        ReceiptImageUrl = url;
        ReceiptImageMissing = !exists && !string.IsNullOrWhiteSpace(Expense.ReceiptImagePath);
    }
}
