using Iris_project.Data;
using Iris_project.Models;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.Expenses;

public class DeleteModel(
    FinanceDbContext db,
    ReceiptImageStore imageStore) : PageModel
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
            // Retain private files because other records can share a reference.
            db.Expenses.Remove(item);
            await db.SaveChangesAsync();

        }
        return RedirectToPage("Index");
    }

    private void ResolveReceipt()
    {
        var (url, exists) = imageStore.Resolve(Expense.ReceiptImagePath);
        ReceiptImageUrl = url;
        ReceiptImageMissing = !exists && !string.IsNullOrWhiteSpace(Expense.ReceiptImagePath);
    }
}
