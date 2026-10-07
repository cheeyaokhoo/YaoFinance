using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Expenses;

public class CreateModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Expense Expense { get; set; } = new();
    public async Task OnGetAsync() => await LoadAccountsAsync();
    public async Task<IActionResult> OnPostAsync()
    {
        if (!await db.Accounts.AnyAsync(account => account.Id == Expense.AccountId && account.IsActive)) ModelState.AddModelError("Expense.AccountId", "Select an active account.");
        if (!ModelState.IsValid) { await LoadAccountsAsync(); return Page(); }
        Expense.Type = "Expense";
        db.Expenses.Add(Expense);
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }

    private async Task LoadAccountsAsync() => ViewData["Accounts"] = await db.Accounts.AsNoTracking().Where(account => account.IsActive).OrderBy(account => account.Name).ToListAsync();
}
