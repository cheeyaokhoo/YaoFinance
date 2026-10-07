using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Accounts;

public class EditModel(FinanceDbContext db) : PageModel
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
        if (id != Account.Id) return BadRequest();
        if (await db.Accounts.AnyAsync(item => item.Id != id && item.Name == Account.Name)) ModelState.AddModelError("Account.Name", "An account with this name already exists.");
        if (!ModelState.IsValid) return Page();
        var item = await db.Accounts.FindAsync(id);
        if (item is null) return NotFound();
        item.Name = Account.Name; item.Type = Account.Type; item.StartingBalance = Account.StartingBalance; item.BalanceAdjustment = Account.BalanceAdjustment; item.Institution = Account.Institution; item.Notes = Account.Notes; item.IsActive = Account.IsActive;
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
