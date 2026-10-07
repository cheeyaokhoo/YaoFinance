using Iris_project.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Budget;

public record BudgetRow(int Id, int Year, int Month, string Category, decimal PlannedAmount, decimal ActualAmount)
{
    public decimal Remaining => PlannedAmount - ActualAmount;
}

public class IndexModel(FinanceDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)] public int Year { get; set; } = DateTime.Today.Year;
    [BindProperty(SupportsGet = true)] public int Month { get; set; } = DateTime.Today.Month;
    public IReadOnlyList<BudgetRow> Rows { get; private set; } = [];

    public async Task OnGetAsync()
    {
        if (Month is < 1 or > 12 || Year is < 2000 or > 9999) return;
        var planned = await db.Budgets.AsNoTracking().Where(item => item.Year == Year && item.Month == Month)
            .OrderBy(item => item.Category).ToListAsync();
        var start = new DateTime(Year, Month, 1);
        var end = start.AddMonths(1);
        var actuals = await db.Expenses.AsNoTracking()
            .Where(item => item.Type == "Expense" && item.Date >= start && item.Date < end)
            .GroupBy(item => item.Category)
            .Select(group => new { Category = group.Key, Amount = group.Sum(item => item.Amount) })
            .ToDictionaryAsync(item => item.Category, item => item.Amount);
        Rows = planned.Select(item => new BudgetRow(item.Id, item.Year, item.Month, item.Category, item.PlannedAmount, actuals.GetValueOrDefault(item.Category))).ToList();
    }
}
