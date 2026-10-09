using Iris_project.Data;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.SavingsPlans;

public record SavingsPlanRow(int Id, string Name, string PlanType, decimal PlannedAmount, string Frequency, int? DayOfMonth, DateTime? NextOccurrence, string Destination, bool IsActive);

public class IndexModel(FinanceDbContext db) : PageModel
{
    public IReadOnlyList<SavingsPlanRow> Rows { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var plans = await db.SavingsPlans.AsNoTracking()
            .Include(plan => plan.Investment)
            .OrderBy(plan => plan.Name)
            .ToListAsync(cancellationToken);
        var today = DateTime.Today;
        Rows = plans.Select(plan => new SavingsPlanRow(
                plan.Id,
                plan.Name,
                plan.PlanType,
                plan.PlannedAmount,
                plan.Frequency,
                plan.DayOfMonth,
                MonthlyScheduleCalculator.NextOccurrence(plan, null, today),
                plan.Investment?.Name ?? plan.Institution ?? "Unlinked allocation",
                plan.IsActive))
            .ToList();
    }
}
