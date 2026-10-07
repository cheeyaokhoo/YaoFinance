using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Accounts;

public class CreateModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Account Account { get; set; } = new();
    public void OnGet() { }
    public async Task<IActionResult> OnPostAsync()
    {
        if (await db.Accounts.AnyAsync(item => item.Name == Account.Name)) ModelState.AddModelError("Account.Name", "An account with this name already exists.");
        if (!ModelState.IsValid) return Page();
        Account.IsActive = true;
        db.Accounts.Add(Account);
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
