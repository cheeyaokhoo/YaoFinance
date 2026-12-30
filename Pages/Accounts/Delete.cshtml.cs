using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Accounts;

public class DeleteModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Account Account { get; set; } = new();
    public bool HasTransactions { get; private set; }
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var item = await db.Accounts.FindAsync(id);
        if (item is null) return NotFound();
        Account = item;
        HasTransactions = await IsReferencedAsync(id);
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(int id)
    {
        var item = await db.Accounts.FindAsync(id);
        if (item is null) return RedirectToPage("Index");
        if (await IsReferencedAsync(id))
        {
            Account = item;
            HasTransactions = true;
            ModelState.AddModelError(string.Empty, "This account has transactions or recurring schedules and cannot be deleted. Archive it to preserve that history.");
            return Page();
        }
        db.Accounts.Remove(item);
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostArchiveAsync(int id)
    {
        var item = await db.Accounts.FindAsync(id);
        if (item is null) return NotFound();
        item.IsActive = false;
        await db.SaveChangesAsync();
        return RedirectToPage("Details", new { id });
    }

    private async Task<bool> IsReferencedAsync(int id) =>
        await db.Expenses.AnyAsync(expense => expense.AccountId == id)
        || await db.IncomeEntries.AnyAsync(income => income.AccountId == id)
        || await db.RecurringTransactions.AnyAsync(r => r.AccountId == id || r.DestinationAccountId == id)
        || await db.Transfers.AnyAsync(transfer => transfer.FromAccountId == id || transfer.ToAccountId == id);
}
