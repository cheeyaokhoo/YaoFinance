using Iris_project.Data;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Services;

public record MonthlyBudget(int Id, int Year, int Month, string Category, decimal PlannedAmount, decimal ActualAmount)
{
    public decimal Remaining => PlannedAmount - ActualAmount;
}

public class BudgetCalculationService(FinanceDbContext db)
{
    public async Task<IReadOnlyList<MonthlyBudget>> GetMonthlyBudgetsAsync(int year, int month, CancellationToken cancellationToken = default)
    {
        if (month is < 1 or > 12 || year is < 2000 or > 9999) return [];

        var planned = await db.Budgets.AsNoTracking()
            .Where(item => item.Year == year && item.Month == month)
            .OrderBy(item => item.Category)
            .ToListAsync(cancellationToken);
        var start = new DateTime(year, month, 1);
        var end = start.AddMonths(1);
        var actuals = await db.Expenses.AsNoTracking()
            .Where(item => item.Type == "Expense" && item.Date >= start && item.Date < end)
            .GroupBy(item => item.Category)
            .Select(group => new { Category = group.Key, Amount = group.Sum(item => item.Amount) })
            .ToDictionaryAsync(item => item.Category, item => item.Amount, cancellationToken);

        return planned.Select(item => new MonthlyBudget(
            item.Id, item.Year, item.Month, item.Category, item.PlannedAmount,
            actuals.GetValueOrDefault(item.Category))).ToList();
    }
}
