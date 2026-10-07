using Iris_project.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.Accounts;

public class IndexModel(AccountBalanceService balances) : PageModel
{
    public IReadOnlyList<AccountBalance> Accounts { get; private set; } = [];
    public async Task OnGetAsync() => Accounts = await balances.GetBalancesAsync();
}
