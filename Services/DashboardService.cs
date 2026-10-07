using Iris_project.Data;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Services;

public record DashboardCategoryTotal(string Category, decimal Amount);
public record DashboardTransaction(string Kind, DateTime Date, string Title, string? Detail, decimal Amount);

public class DashboardSummary
{
    public DateTime Month { get; init; }
    public decimal MonthlyIncome { get; init; }
    public decimal MonthlyExpenses { get; init; }
    public decimal RemainingCashFlow => MonthlyIncome - MonthlyExpenses;
    public decimal AccountBalances { get; init; }
    public decimal OtherAssets { get; init; }
    public decimal TotalInvestments { get; init; }
    public decimal TotalAssets => AccountBalances + OtherAssets;
    public decimal TotalLiabilities { get; init; }
    public decimal NetWorth => TotalAssets + TotalInvestments - TotalLiabilities;
    public IReadOnlyList<DashboardCategoryTotal> ExpenseBreakdown { get; init; } = [];
    public IReadOnlyList<DashboardTransaction> RecentTransactions { get; init; } = [];
}

public class DashboardService(FinanceDbContext db, AccountBalanceService accountBalanceService)
{
    public async Task<DashboardSummary> GetSummaryAsync(DateTime month, CancellationToken cancellationToken = default)
    {
        var start = new DateTime(month.Year, month.Month, 1);
        var end = start.AddMonths(1);

        var income = await db.IncomeEntries.AsNoTracking()
            .Where(item => item.Date >= start && item.Date < end)
            .SumAsync(item => (decimal?)item.Amount, cancellationToken) ?? 0;
        var expenses = await db.Expenses.AsNoTracking()
            .Where(item => item.Date >= start && item.Date < end && item.Type == "Expense")
            .SumAsync(item => (decimal?)item.Amount, cancellationToken) ?? 0;

        var groupedBreakdown = await db.Expenses.AsNoTracking()
            .Where(item => item.Date >= start && item.Date < end && item.Type == "Expense")
            .GroupBy(item => item.Category)
            .Select(group => new { Category = group.Key, Amount = group.Sum(item => item.Amount) })
            .OrderByDescending(item => item.Amount)
            .ToListAsync(cancellationToken);
        var breakdown = groupedBreakdown
            .Select(item => new DashboardCategoryTotal(item.Category, item.Amount))
            .ToList();

        var incomeItems = await db.IncomeEntries.AsNoTracking()
            .Select(item => new DashboardTransaction("Income", item.Date, item.Source, item.Account == null ? null : item.Account.Name, item.Amount))
            .ToListAsync(cancellationToken);
        var expenseItems = await db.Expenses.AsNoTracking()
            .Where(item => item.Type == "Expense")
            .Select(item => new DashboardTransaction("Expense", item.Date, item.Merchant ?? item.Category, item.Account == null ? item.Category : item.Account.Name, -item.Amount))
            .ToListAsync(cancellationToken);

        var accountBalances = (await accountBalanceService.GetBalancesAsync(cancellationToken)).Sum(item => item.CurrentBalance);
        var otherAssets = await db.Assets.AsNoTracking().SumAsync(item => (decimal?)item.CurrentValue, cancellationToken) ?? 0;
        var totalInvestments = await db.Investments.AsNoTracking().SumAsync(item => (decimal?)item.CurrentValue, cancellationToken) ?? 0;
        var totalLiabilities = await db.Liabilities.AsNoTracking().SumAsync(item => (decimal?)item.CurrentBalance, cancellationToken) ?? 0;

        return new DashboardSummary
        {
            Month = start,
            MonthlyIncome = income,
            MonthlyExpenses = expenses,
            AccountBalances = accountBalances,
            OtherAssets = otherAssets,
            TotalInvestments = totalInvestments,
            TotalLiabilities = totalLiabilities,
            ExpenseBreakdown = breakdown,
            RecentTransactions = incomeItems.Concat(expenseItems)
                .OrderByDescending(item => item.Date)
                .Take(8)
                .ToList()
        };
    }
}
