using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Accounts;

public class DeleteModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Account Account { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var item = await db.Accounts.FindAsync(id);
        if (item is null) return NotFound();
        Account = item;
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(int id)
    {
        var item = await db.Accounts.FindAsync(id);
        if (item is null) return RedirectToPage("Index");
        if (await db.Expenses.AnyAsync(expense => expense.AccountId == id) || await db.IncomeEntries.AnyAsync(income => income.AccountId == id))
        {
            Account = item;
            ModelState.AddModelError(string.Empty, "This account is used by transactions. Reassign or delete those transactions before deleting the account.");
            return Page();
        }
        db.Accounts.Remove(item);
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
