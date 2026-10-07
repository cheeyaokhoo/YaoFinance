using Iris_project.Data;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Services;

public record FinanceTransaction(
    int Id,
    DateTime Date,
    string Type,
    string Description,
    string Account,
    string? Category,
    decimal Amount,
    int? AccountId = null,
    string? Direction = null);

public class TransactionQueryService(FinanceDbContext db)
{
    public async Task<IReadOnlyList<FinanceTransaction>> GetTransactionsAsync(
        string? type = null,
        int? accountId = null,
        DateTime? from = null,
        DateTime? to = null,
        string? search = null,
        int? take = null,
        CancellationToken cancellationToken = default)
    {
        var text = search?.Trim();
        var expensesQuery = db.Expenses.AsNoTracking().Where(item => item.Type == "Expense");
        if (accountId.HasValue) expensesQuery = expensesQuery.Where(item => item.AccountId == accountId.Value);
        if (from.HasValue) expensesQuery = expensesQuery.Where(item => item.Date >= from.Value.Date);
        if (to.HasValue) expensesQuery = expensesQuery.Where(item => item.Date < to.Value.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(text)) expensesQuery = expensesQuery.Where(item => (item.Merchant != null && item.Merchant.Contains(text)) || item.Category.Contains(text) || (item.Description != null && item.Description.Contains(text)));

        var expenses = type is null or "Expense"
            ? await expensesQuery.Select(item => new FinanceTransaction(item.Id, item.Date, "Expense", item.Merchant ?? item.Category, item.Account!.Name, item.Category, item.Amount, item.AccountId)).ToListAsync(cancellationToken)
            : [];

        var incomeQuery = db.IncomeEntries.AsNoTracking().AsQueryable();
        if (accountId.HasValue) incomeQuery = incomeQuery.Where(item => item.AccountId == accountId.Value);
        if (from.HasValue) incomeQuery = incomeQuery.Where(item => item.Date >= from.Value.Date);
        if (to.HasValue) incomeQuery = incomeQuery.Where(item => item.Date < to.Value.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(text)) incomeQuery = incomeQuery.Where(item => item.Source.Contains(text) || (item.Description != null && item.Description.Contains(text)));
        var income = type is null or "Income"
            ? await incomeQuery.Select(item => new FinanceTransaction(item.Id, item.Date, "Income", item.Source, item.Account!.Name, null, item.Amount, item.AccountId)).ToListAsync(cancellationToken)
            : [];

        var transferQuery = db.Transfers.AsNoTracking().AsQueryable();
        if (accountId.HasValue) transferQuery = transferQuery.Where(item => item.FromAccountId == accountId.Value || item.ToAccountId == accountId.Value);
        if (from.HasValue) transferQuery = transferQuery.Where(item => item.Date >= from.Value.Date);
        if (to.HasValue) transferQuery = transferQuery.Where(item => item.Date < to.Value.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(text)) transferQuery = transferQuery.Where(item => (item.Description != null && item.Description.Contains(text)) || item.FromAccount!.Name.Contains(text) || item.ToAccount!.Name.Contains(text));
        var transfers = type is null or "Transfer"
            ? await transferQuery.Select(item => new FinanceTransaction(
                item.Id,
                item.Date,
                "Transfer",
                item.Description ?? "Account transfer",
                item.FromAccount!.Name + " → " + item.ToAccount!.Name,
                null,
                item.Amount,
                accountId,
                accountId.HasValue ? (item.FromAccountId == accountId.Value ? "Out" : "In") : null)).ToListAsync(cancellationToken)
            : [];

        var results = expenses.Concat(income).Concat(transfers)
            .OrderByDescending(item => item.Date)
            .ThenByDescending(item => item.Id);
        return take.HasValue ? results.Take(Math.Clamp(take.Value, 1, 500)).ToList() : results.ToList();
    }
}
