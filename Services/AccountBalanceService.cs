using Iris_project.Data;
using Iris_project.Models;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Services;

public record AccountBalance(Account Account, decimal CurrentBalance);

public class AccountBalanceService(FinanceDbContext db)
{
    public async Task<IReadOnlyList<AccountBalance>> GetBalancesAsync(CancellationToken cancellationToken = default)
    {
        var accounts = await db.Accounts.AsNoTracking().OrderBy(account => account.Name).ToListAsync(cancellationToken);
        var incomeByAccount = await db.IncomeEntries.AsNoTracking()
            .GroupBy(income => income.AccountId)
            .Select(group => new { AccountId = group.Key, Total = group.Sum(income => income.Amount) })
            .ToDictionaryAsync(group => group.AccountId, group => group.Total, cancellationToken);
        var expensesByAccount = await db.Expenses.AsNoTracking()
            .Where(expense => expense.Type == "Expense")
            .GroupBy(expense => expense.AccountId)
            .Select(group => new { AccountId = group.Key, Total = group.Sum(expense => expense.Amount) })
            .ToDictionaryAsync(group => group.AccountId, group => group.Total, cancellationToken);
        var transfersInByAccount = await db.Transfers.AsNoTracking()
            .GroupBy(transfer => transfer.ToAccountId)
            .Select(group => new { AccountId = group.Key, Total = group.Sum(transfer => transfer.Amount) })
            .ToDictionaryAsync(group => group.AccountId, group => group.Total, cancellationToken);
        var transfersOutByAccount = await db.Transfers.AsNoTracking()
            .GroupBy(transfer => transfer.FromAccountId)
            .Select(group => new { AccountId = group.Key, Total = group.Sum(transfer => transfer.Amount) })
            .ToDictionaryAsync(group => group.AccountId, group => group.Total, cancellationToken);

        return accounts.Select(account => new AccountBalance(
            account,
            account.StartingBalance
            + account.BalanceAdjustment
            + incomeByAccount.GetValueOrDefault(account.Id)
            - expensesByAccount.GetValueOrDefault(account.Id)
            + transfersInByAccount.GetValueOrDefault(account.Id)
            - transfersOutByAccount.GetValueOrDefault(account.Id)))
            .ToList();
    }
}
