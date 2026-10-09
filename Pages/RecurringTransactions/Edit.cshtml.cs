using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.RecurringTransactions;

public class EditModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public RecurringTransaction Schedule { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        var item = await db.RecurringTransactions.AsNoTracking().FirstOrDefaultAsync(schedule => schedule.Id == id, cancellationToken);
        if (item is null) return NotFound();
        Schedule = item;
        await LoadAccountsAsync(cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        if (id != Schedule.Id) return BadRequest();
        var existing = await db.RecurringTransactions.FindAsync([id], cancellationToken);
        if (existing is null) return NotFound();

        if (Schedule.Frequency != "Monthly") ModelState.AddModelError("Schedule.Frequency", "Monthly schedules are currently supported.");
        if (Schedule.EndDate.HasValue && Schedule.EndDate.Value.Date < Schedule.StartDate.Date) ModelState.AddModelError("Schedule.EndDate", "End date must be on or after the start date.");
        if (Schedule.Type == "Expense" && string.IsNullOrWhiteSpace(Schedule.Category)) ModelState.AddModelError("Schedule.Category", "Category is required for expenses.");
        if (Schedule.Type == "Transfer")
        {
            if (!Schedule.DestinationAccountId.HasValue) ModelState.AddModelError("Schedule.DestinationAccountId", "Choose a destination account for transfers.");
            else if (Schedule.DestinationAccountId == Schedule.AccountId) ModelState.AddModelError("Schedule.DestinationAccountId", "Source and destination accounts must be different.");
        }
        if (!await db.Accounts.AnyAsync(account => account.Id == Schedule.AccountId && (account.IsActive || account.Id == existing.AccountId), cancellationToken))
            ModelState.AddModelError("Schedule.AccountId", "Select an active account.");
        if (Schedule.Type == "Transfer" && Schedule.DestinationAccountId.HasValue
            && !await db.Accounts.AnyAsync(account => account.Id == Schedule.DestinationAccountId.Value && (account.IsActive || account.Id == existing.DestinationAccountId), cancellationToken))
            ModelState.AddModelError("Schedule.DestinationAccountId", "Select an active destination account.");

        if (!ModelState.IsValid)
        {
            await LoadAccountsAsync(cancellationToken);
            return Page();
        }

        existing.Name = Schedule.Name;
        existing.Type = Schedule.Type;
        existing.Amount = Schedule.Amount;
        existing.Frequency = "Monthly";
        existing.ScheduledDay = Schedule.ScheduledDay;
        existing.StartDate = Schedule.StartDate;
        existing.EndDate = Schedule.EndDate;
        existing.IsActive = Schedule.IsActive;
        existing.AccountId = Schedule.AccountId;
        existing.DestinationAccountId = Schedule.Type == "Transfer" ? Schedule.DestinationAccountId : null;
        existing.Category = Schedule.Type == "Expense" ? Schedule.Category : null;
        existing.Description = Schedule.Description;
        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage("Index");
    }

    private async Task LoadAccountsAsync(CancellationToken cancellationToken)
    {
        ViewData["Accounts"] = await db.Accounts.AsNoTracking()
            .Where(account => account.IsActive || account.Id == Schedule.AccountId)
            .OrderBy(account => account.Name).ToListAsync(cancellationToken);
        ViewData["DestinationAccounts"] = await db.Accounts.AsNoTracking()
            .Where(account => account.IsActive || account.Id == Schedule.DestinationAccountId)
            .OrderBy(account => account.Name).ToListAsync(cancellationToken);
    }
}
