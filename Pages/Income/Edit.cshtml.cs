using Iris_project.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Income;

public class EditModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Iris_project.Models.Income Income { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var item = await db.IncomeEntries.FindAsync(id);
        if (item is null) return NotFound();
        Income = item;
        await LoadAccountsAsync();
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (id != Income.Id) return BadRequest();
        var item = await db.IncomeEntries.FindAsync(id);
        if (item is null) return NotFound();
        if (!await db.Accounts.AnyAsync(account => account.Id == Income.AccountId && (account.IsActive || account.Id == item.AccountId))) ModelState.AddModelError("Income.AccountId", "Select an active account.");
        if (!ModelState.IsValid) { await LoadAccountsAsync(); return Page(); }
        item.Date = Income.Date; item.Source = Income.Source; item.Amount = Income.Amount; item.AccountId = Income.AccountId; item.Description = Income.Description;
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
    private async Task LoadAccountsAsync() => ViewData["Accounts"] = await db.Accounts.AsNoTracking().Where(account => account.IsActive || account.Id == Income.AccountId).OrderBy(account => account.Name).ToListAsync();
}
