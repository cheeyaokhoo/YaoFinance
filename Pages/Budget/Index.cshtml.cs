using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.Budget;

public class IndexModel(BudgetCalculationService calculator) : PageModel
{
    [BindProperty(SupportsGet = true)] public int Year { get; set; } = DateTime.Today.Year;
    [BindProperty(SupportsGet = true)] public int Month { get; set; } = DateTime.Today.Month;
    public IReadOnlyList<MonthlyBudget> Rows { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Rows = await calculator.GetMonthlyBudgetsAsync(Year, Month);
    }
}
