using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.RecurringTransactions;

public class CreateModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public RecurringTransaction Schedule { get; set; } = new();

    public async Task OnGetAsync(CancellationToken cancellationToken) => await LoadAccountsAsync(cancellationToken);

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await ValidateScheduleAsync(null, cancellationToken);
        if (!ModelState.IsValid)
        {
            await LoadAccountsAsync(cancellationToken);
            return Page();
        }

        Schedule.Type = Schedule.Type.Trim();
        Schedule.Frequency = "Monthly";
        if (Schedule.Type == "Expense") Schedule.DestinationAccountId = null;
        db.RecurringTransactions.Add(Schedule);
        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage("Index");
    }

    private async Task ValidateScheduleAsync(int? existingId, CancellationToken cancellationToken)
    {
        if (Schedule.Frequency != "Monthly") ModelState.AddModelError("Schedule.Frequency", "Monthly schedules are currently supported.");
        if (Schedule.EndDate.HasValue && Schedule.EndDate.Value.Date < Schedule.StartDate.Date) ModelState.AddModelError("Schedule.EndDate", "End date must be on or after the start date.");
        if (Schedule.Type == "Expense" && string.IsNullOrWhiteSpace(Schedule.Category)) ModelState.AddModelError("Schedule.Category", "Category is required for expenses.");
        if (Schedule.Type == "Transfer")
        {
            if (!Schedule.DestinationAccountId.HasValue) ModelState.AddModelError("Schedule.DestinationAccountId", "Choose a destination account for transfers.");
            else if (Schedule.DestinationAccountId == Schedule.AccountId) ModelState.AddModelError("Schedule.DestinationAccountId", "Source and destination accounts must be different.");
        }

        var sourceAllowed = await db.Accounts.AnyAsync(account => account.Id == Schedule.AccountId
            && (account.IsActive || (existingId.HasValue && existingId == account.Id)), cancellationToken);
        if (!sourceAllowed) ModelState.AddModelError("Schedule.AccountId", "Select an active account.");

        if (Schedule.Type == "Transfer" && Schedule.DestinationAccountId.HasValue)
        {
            var destinationAllowed = await db.Accounts.AnyAsync(account => account.Id == Schedule.DestinationAccountId.Value
                && (account.IsActive || (existingId.HasValue && existingId == account.Id)), cancellationToken);
            if (!destinationAllowed) ModelState.AddModelError("Schedule.DestinationAccountId", "Select an active destination account.");
        }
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
