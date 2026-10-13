using Iris_project.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.NetWorth;

public class IndexModel(NetWorthService netWorthService) : PageModel
{
    public NetWorthSummary Summary { get; private set; } = new();
    public IReadOnlyList<AccountBalance> Accounts => Summary.Accounts;
    public decimal OtherAssets => Summary.AssetTotal;
    public decimal Investments => Summary.InvestmentTotal;
    public decimal Liabilities => Summary.LiabilityTotal;
    public decimal TotalAccountBalances => Summary.AccountTotal;
    public decimal TotalAssets => Summary.AccountTotal + Summary.AssetTotal;
    public decimal NetWorth => Summary.NetWorth;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Summary = await netWorthService.GetSummaryAsync(cancellationToken);
    }
}
