using Iris_project.Data;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Services;

public record DashboardCategoryTotal(string Category, decimal Amount);
public record DashboardTransaction(string Kind, DateTime Date, string Title, string? Detail, decimal Amount);
public record UpcomingScheduledItem(string Kind, DateTime Date, string Name, decimal Amount, string Account);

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
    public IReadOnlyList<AccountBalance> ActiveAccounts { get; init; } = [];
    public IReadOnlyList<DashboardCategoryTotal> ExpenseBreakdown { get; init; } = [];
    public IReadOnlyList<DashboardTransaction> RecentTransactions { get; init; } = [];
    public IReadOnlyList<UpcomingScheduledItem> UpcomingItems { get; init; } = [];
}

public class DashboardService(FinanceDbContext db, AccountBalanceService accountBalanceService, TransactionQueryService transactions)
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

        var recentTransactions = await transactions.GetTransactionsAsync(take: 8, cancellationToken: cancellationToken);

        var allAccounts = await accountBalanceService.GetBalancesAsync(cancellationToken);
        var accountBalances = allAccounts.Sum(item => item.CurrentBalance);
        var activeAccounts = allAccounts.Where(item => item.Account.IsActive).ToList();
        var otherAssets = await db.Assets.AsNoTracking().SumAsync(item => (decimal?)item.CurrentValue, cancellationToken) ?? 0;
        var totalInvestments = await db.Investments.AsNoTracking().SumAsync(item => (decimal?)item.CurrentValue, cancellationToken) ?? 0;
        var totalLiabilities = await db.Liabilities.AsNoTracking().SumAsync(item => (decimal?)item.CurrentBalance, cancellationToken) ?? 0;

        var today = DateTime.Today;
        var schedules = await db.RecurringTransactions.AsNoTracking()
            .Include(item => item.Account)
            .Include(item => item.DestinationAccount)
            .Where(item => item.IsActive)
            .ToListAsync(cancellationToken);
        var lastOccurrenceDates = await db.RecurringTransactionOccurrences.AsNoTracking()
            .GroupBy(item => item.RecurringTransactionId)
            .Select(group => new { Id = group.Key, Date = group.Max(item => item.OccurrenceDate) })
            .ToDictionaryAsync(item => item.Id, item => (DateTime?)item.Date, cancellationToken);
        var upcoming = schedules.Select(schedule =>
            {
                var date = MonthlyScheduleCalculator.NextOccurrence(schedule, lastOccurrenceDates.GetValueOrDefault(schedule.Id), today);
                var destination = schedule.Type == "Transfer" && schedule.DestinationAccount is not null
                    ? $"{schedule.Account?.Name} → {schedule.DestinationAccount.Name}"
                    : schedule.Account?.Name ?? "Unavailable account";
                return date.HasValue
                    ? new UpcomingScheduledItem(schedule.Type, date.Value, schedule.Name, schedule.Amount, destination)
                    : null;
            })
            .Where(item => item is not null)
            .Cast<UpcomingScheduledItem>();
        var plans = await db.SavingsPlans.AsNoTracking()
            .Include(item => item.Investment)
            .Where(item => item.IsActive)
            .ToListAsync(cancellationToken);
        var upcomingPlans = plans.Select(plan =>
            {
                var date = MonthlyScheduleCalculator.NextOccurrence(plan, null, today);
                var destination = plan.Investment?.Name ?? plan.Institution ?? "Investment plan";
                return date.HasValue
                    ? new UpcomingScheduledItem("Plan", date.Value, plan.Name, plan.PlannedAmount, destination)
                    : null;
            })
            .Where(item => item is not null)
            .Cast<UpcomingScheduledItem>();

        return new DashboardSummary
        {
            Month = start,
            MonthlyIncome = income,
            MonthlyExpenses = expenses,
            AccountBalances = accountBalances,
            OtherAssets = otherAssets,
            TotalInvestments = totalInvestments,
            TotalLiabilities = totalLiabilities,
            ActiveAccounts = activeAccounts,
            ExpenseBreakdown = breakdown,
            RecentTransactions = recentTransactions.Select(item => new DashboardTransaction(
                item.Type, item.Date, item.Type == "Transfer" ? item.Account : item.Description,
                item.Type == "Transfer" ? item.Description : item.Account,
                item.Type == "Expense" ? -item.Amount : item.Amount)).ToList(),
            UpcomingItems = upcoming.Concat(upcomingPlans).OrderBy(item => item.Date).Take(5).ToList()
        };
    }
}
