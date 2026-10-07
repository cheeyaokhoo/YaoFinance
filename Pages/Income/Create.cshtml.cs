using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Income;

public class CreateModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Iris_project.Models.Income Income { get; set; } = new();
    public async Task OnGetAsync() => await LoadAccountsAsync();
    public async Task<IActionResult> OnPostAsync()
    {
        if (!await db.Accounts.AnyAsync(account => account.Id == Income.AccountId && account.IsActive)) ModelState.AddModelError("Income.AccountId", "Select an active account.");
        if (!ModelState.IsValid) { await LoadAccountsAsync(); return Page(); }
        db.IncomeEntries.Add(Income);
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
    private async Task LoadAccountsAsync() => ViewData["Accounts"] = await db.Accounts.AsNoTracking().Where(account => account.IsActive).OrderBy(account => account.Name).ToListAsync();
}
