using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Expenses;

public class EditModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Expense Expense { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var expense = await db.Expenses.FindAsync(id);
        if (expense is null) return NotFound();
        Expense = expense;
        await LoadAccountsAsync();
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (id != Expense.Id) return BadRequest();
        var existing = await db.Expenses.FindAsync(id);
        if (existing is null) return NotFound();
        if (!await db.Accounts.AnyAsync(account => account.Id == Expense.AccountId && (account.IsActive || account.Id == existing.AccountId))) ModelState.AddModelError("Expense.AccountId", "Select an active account.");
        if (!ModelState.IsValid) { await LoadAccountsAsync(); return Page(); }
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

    private async Task LoadAccountsAsync() => ViewData["Accounts"] = await db.Accounts.AsNoTracking().Where(account => account.IsActive || account.Id == Expense.AccountId).OrderBy(account => account.Name).ToListAsync();
}
