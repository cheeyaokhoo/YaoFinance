using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Accounts;

public class DetailsModel(AccountBalanceService balances, TransactionQueryService transactions) : PageModel
{
    public AccountBalance? Balance { get; private set; }
    public IReadOnlyList<FinanceTransaction> RecentTransactions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        var allBalances = await balances.GetBalancesAsync(cancellationToken);
        Balance = allBalances.FirstOrDefault(item => item.Account.Id == id);
        if (Balance is null) return NotFound();
        RecentTransactions = await transactions.GetTransactionsAsync(accountId: id, take: 25, cancellationToken: cancellationToken);
        return Page();
    }
}
