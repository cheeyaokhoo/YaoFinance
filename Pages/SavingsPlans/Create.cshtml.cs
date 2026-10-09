using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.SavingsPlans;

public class CreateModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public SavingsPlan Plan { get; set; } = new();

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Plan.StartDate = DateTime.Today;
        Plan.DayOfMonth = DateTime.Today.Day;
        await LoadInvestmentsAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        ValidatePlan();
        if (Plan.InvestmentId.HasValue && !await db.Investments.AnyAsync(item => item.Id == Plan.InvestmentId.Value, cancellationToken))
            ModelState.AddModelError("Plan.InvestmentId", "Select an existing investment.");
        if (!ModelState.IsValid)
        {
            await LoadInvestmentsAsync(cancellationToken);
            return Page();
        }

        Plan.Frequency = "Monthly";
        db.SavingsPlans.Add(Plan);
        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage("Index");
    }

    private void ValidatePlan()
    {
        if (Plan.Frequency != "Monthly") ModelState.AddModelError("Plan.Frequency", "Monthly plans are currently supported.");
        if (!Plan.DayOfMonth.HasValue) ModelState.AddModelError("Plan.DayOfMonth", "Choose a scheduled day.");
        if (Plan.EndDate.HasValue && Plan.EndDate.Value.Date < Plan.StartDate.Date) ModelState.AddModelError("Plan.EndDate", "End date must be on or after the start date.");
    }

    private async Task LoadInvestmentsAsync(CancellationToken cancellationToken) =>
        ViewData["Investments"] = await db.Investments.AsNoTracking().OrderBy(item => item.Name).ToListAsync(cancellationToken);
}
