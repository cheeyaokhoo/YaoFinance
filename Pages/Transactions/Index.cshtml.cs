using Iris_project.Data;
using Iris_project.Models;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Transactions;

public class IndexModel(FinanceDbContext db, TransactionQueryService transactions) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string? Type { get; set; }
    [BindProperty(SupportsGet = true)] public int? AccountId { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? To { get; set; }
    public IReadOnlyList<Account> Accounts { get; private set; } = [];
    public IReadOnlyList<FinanceTransaction> Items { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Accounts = await db.Accounts.AsNoTracking().OrderBy(account => account.Name).ToListAsync(cancellationToken);
        if (From.HasValue && To.HasValue && From.Value.Date > To.Value.Date)
        {
            ModelState.AddModelError(string.Empty, "Start date must be on or before end date.");
            return;
        }
        var type = Type is "Expense" or "Income" or "Transfer" ? Type : null;
        Items = await transactions.GetTransactionsAsync(type, AccountId, From, To, Search, cancellationToken: cancellationToken);
    }
}
