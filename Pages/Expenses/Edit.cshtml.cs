using Iris_project.Data;
using Iris_project.Models;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Expenses;

public class EditModel(FinanceDbContext db, ReceiptImageStore imageStore) : PageModel
{
    [BindProperty] public Expense Expense { get; set; } = new();

    /// <summary>收据图片的浏览器可用 URL；无收据或路径非法时为 null。</summary>
    public string? ReceiptImageUrl { get; private set; }

    /// <summary>
    /// 记录里存在收据路径，但磁盘上的文件已经不在了（例如手动删除了 uploads 里的图片）。
    /// 视图据此提示用户"收据已被删除"，而不是显示一个坏掉的图片链接。
    /// </summary>
    public bool ReceiptImageMissing { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var expense = await db.Expenses.FindAsync(id);
        if (expense is null) return NotFound();
        Expense = expense;
        ResolveReceipt();
        await LoadLookupsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (id != Expense.Id) return BadRequest();
        var existing = await db.Expenses.FindAsync(id);
        if (existing is null) return NotFound();
        if (!await db.Accounts.AnyAsync(account => account.Id == Expense.AccountId && (account.IsActive || account.Id == existing.AccountId))) ModelState.AddModelError("Expense.AccountId", "Select an active account.");
        if (!ModelState.IsValid) { await LoadLookupsAsync(); return Page(); }
        existing.Date = Expense.Date;
        existing.Amount = Expense.Amount;
        existing.Type = Expense.Type;
        existing.Category = Expense.Category;
        existing.SubCategory = Expense.SubCategory;
        existing.Merchant = Expense.Merchant;
        existing.AccountId = Expense.AccountId;
        existing.Description = Expense.Description;
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }

    /// <summary>
    /// 判断收据图片是否仍然存在。
    /// Expense 是 [BindProperty]，编辑时 ReceiptImagePath 不会回传（表单里没有该字段），
    /// 因此这里读取的是数据库里的值，不需要担心被篡改。
    /// </summary>
    private void ResolveReceipt()
    {
        var (url, exists) = imageStore.Resolve(Expense.ReceiptImagePath);

        ReceiptImageUrl = url;
        // 只在「数据库里有路径、但文件已不在」时才提示已删除；
        // 手动录入（路径为空）不显示任何提示。
        ReceiptImageMissing = !exists && !string.IsNullOrWhiteSpace(Expense.ReceiptImagePath);
    }

    private async Task LoadLookupsAsync()
    {
        ViewData["Accounts"] = await db.Accounts.AsNoTracking()
            .Where(account => account.IsActive || account.Id == Expense.AccountId)
            .OrderBy(account => account.Name).ToListAsync();

        // _ExpenseForm 是 Create / Edit 共用的，两边都必须提供分类选项。
        ViewData["Categories"] = ReceiptCategoryNormalizer.BuildAllowedCategories(
            await db.Expenses.AsNoTracking().Select(expense => expense.Category).Distinct().ToListAsync());
    }
}
