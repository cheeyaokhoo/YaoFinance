using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.SavingsPlans;

public class EditModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public SavingsPlan Plan { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        var item = await db.SavingsPlans.AsNoTracking().FirstOrDefaultAsync(plan => plan.Id == id, cancellationToken);
        if (item is null) return NotFound();
        Plan = item;
        await LoadInvestmentsAsync(cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        if (id != Plan.Id) return BadRequest();
        var existing = await db.SavingsPlans.FindAsync([id], cancellationToken);
        if (existing is null) return NotFound();
        if (Plan.Frequency != "Monthly") ModelState.AddModelError("Plan.Frequency", "Monthly plans are currently supported.");
        if (!Plan.DayOfMonth.HasValue) ModelState.AddModelError("Plan.DayOfMonth", "Choose a scheduled day.");
        if (Plan.EndDate.HasValue && Plan.EndDate.Value.Date < Plan.StartDate.Date) ModelState.AddModelError("Plan.EndDate", "End date must be on or after the start date.");
        if (Plan.InvestmentId.HasValue && !await db.Investments.AnyAsync(item => item.Id == Plan.InvestmentId.Value, cancellationToken))
            ModelState.AddModelError("Plan.InvestmentId", "Select an existing investment.");
        if (!ModelState.IsValid)
        {
            await LoadInvestmentsAsync(cancellationToken);
            return Page();
        }

        existing.Name = Plan.Name;
        existing.PlanType = Plan.PlanType;
        existing.PlannedAmount = Plan.PlannedAmount;
        existing.Frequency = "Monthly";
        existing.DayOfMonth = Plan.DayOfMonth;
        existing.StartDate = Plan.StartDate;
        existing.EndDate = Plan.EndDate;
        existing.IsActive = Plan.IsActive;
        existing.InvestmentId = Plan.InvestmentId;
        existing.Institution = Plan.Institution;
        existing.Notes = Plan.Notes;
        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage("Index");
    }

    private async Task LoadInvestmentsAsync(CancellationToken cancellationToken) =>
        ViewData["Investments"] = await db.Investments.AsNoTracking().OrderBy(item => item.Name).ToListAsync(cancellationToken);
}
