using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Transfers;

public class CreateModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Transfer Transfer { get; set; } = new();

    public async Task OnGetAsync() => await LoadAccountsAsync();

    public async Task<IActionResult> OnPostAsync()
    {
        if (Transfer.FromAccountId == Transfer.ToAccountId) ModelState.AddModelError(string.Empty, "Choose two different accounts.");
        var validAccounts = await db.Accounts.AsNoTracking()
            .Where(account => account.IsActive && (account.Id == Transfer.FromAccountId || account.Id == Transfer.ToAccountId))
            .CountAsync();
        if (validAccounts != 2) ModelState.AddModelError(string.Empty, "Choose two active accounts.");
        if (!ModelState.IsValid) { await LoadAccountsAsync(); return Page(); }

        db.Transfers.Add(Transfer);
        await db.SaveChangesAsync();
        return RedirectToPage("/Transactions/Index");
    }

    private async Task LoadAccountsAsync() => ViewData["Accounts"] = await db.Accounts.AsNoTracking()
        .Where(account => account.IsActive).OrderBy(account => account.Name).ToListAsync();
}
