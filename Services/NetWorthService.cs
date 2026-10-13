using Iris_project.Data;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Services;

public class NetWorthSummary
{
    public IReadOnlyList<AccountBalance> Accounts { get; init; } = [];
    public IReadOnlyList<Iris_project.Models.Asset> Assets { get; init; } = [];
    public IReadOnlyList<Iris_project.Models.Investment> Investments { get; init; } = [];
    public IReadOnlyList<Iris_project.Models.Liability> Liabilities { get; init; } = [];
    public decimal AccountTotal => Accounts.Sum(item => item.CurrentBalance);
    public decimal AssetTotal => Assets.Sum(item => item.CurrentValue);
    public decimal InvestmentTotal => Investments.Sum(item => item.CurrentValue);
    public decimal LiabilityTotal => Liabilities.Sum(item => item.CurrentBalance);
    public decimal NetWorth => AccountTotal + AssetTotal + InvestmentTotal - LiabilityTotal;
}

public class NetWorthService(
    FinanceDbContext db,
    AccountBalanceService accountBalanceService)
{
    public async Task<NetWorthSummary> GetSummaryAsync(CancellationToken cancellationToken = default) => new()
    {
        Accounts = await accountBalanceService.GetBalancesAsync(cancellationToken),
        Assets = await db.Assets.AsNoTracking().OrderBy(item => item.Name).ToListAsync(cancellationToken),
        Investments = await db.Investments.AsNoTracking().OrderBy(item => item.Name).ToListAsync(cancellationToken),
        Liabilities = await db.Liabilities.AsNoTracking().OrderBy(item => item.Name).ToListAsync(cancellationToken)
    };
}
