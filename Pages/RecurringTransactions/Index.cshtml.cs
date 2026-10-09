using Iris_project.Data;
using Iris_project.Models;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.RecurringTransactions;

public record RecurringTransactionRow(
    int Id,
    string Name,
    string Type,
    decimal Amount,
    string Frequency,
    int ScheduledDay,
    DateTime? NextOccurrence,
    string Account,
    string? DestinationAccount,
    bool IsActive);

public class IndexModel(FinanceDbContext db, RecurringTransactionPostingService posting) : PageModel
{
    public IReadOnlyList<RecurringTransactionRow> Rows { get; private set; } = [];
    [TempData] public int? PostedCount { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var schedules = await db.RecurringTransactions.AsNoTracking()
            .Include(item => item.Account)
            .Include(item => item.DestinationAccount)
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);
        var lastOccurrences = await db.RecurringTransactionOccurrences.AsNoTracking()
            .GroupBy(item => item.RecurringTransactionId)
            .Select(group => new { Id = group.Key, Date = group.Max(item => item.OccurrenceDate) })
            .ToDictionaryAsync(item => item.Id, item => (DateTime?)item.Date, cancellationToken);
        var today = DateTime.Today;

        Rows = schedules.Select(item => new RecurringTransactionRow(
                item.Id,
                item.Name,
                item.Type,
                item.Amount,
                item.Frequency,
                item.ScheduledDay,
                MonthlyScheduleCalculator.NextOccurrence(item, lastOccurrences.GetValueOrDefault(item.Id), today),
                item.Account?.Name ?? "Unavailable account",
                item.DestinationAccount?.Name,
                item.IsActive))
            .ToList();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id, CancellationToken cancellationToken)
    {
        var schedule = await db.RecurringTransactions.FindAsync([id], cancellationToken);
        if (schedule is null) return NotFound();
        schedule.IsActive = !schedule.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostProcessDueAsync(CancellationToken cancellationToken)
    {
        PostedCount = await posting.PostDueOccurrencesAsync(cancellationToken: cancellationToken);
        return RedirectToPage();
    }
}
