using Iris_project.Data;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.NetWorth;

public class IndexModel(FinanceDbContext db, AccountBalanceService accountBalanceService) : PageModel
{
    public IReadOnlyList<AccountBalance> Accounts { get; private set; } = [];
    public decimal OtherAssets { get; private set; }
    public decimal Investments { get; private set; }
    public decimal Liabilities { get; private set; }
    public decimal TotalAccountBalances => Accounts.Sum(item => item.CurrentBalance);
    public decimal TotalAssets => TotalAccountBalances + OtherAssets;
    public decimal NetWorth => TotalAssets + Investments - Liabilities;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Accounts = await accountBalanceService.GetBalancesAsync(cancellationToken);
        OtherAssets = await db.Assets.AsNoTracking().SumAsync(item => (decimal?)item.CurrentValue, cancellationToken) ?? 0;
        Investments = await db.Investments.AsNoTracking().SumAsync(item => (decimal?)item.CurrentValue, cancellationToken) ?? 0;
        Liabilities = await db.Liabilities.AsNoTracking().SumAsync(item => (decimal?)item.CurrentBalance, cancellationToken) ?? 0;
    }
}
