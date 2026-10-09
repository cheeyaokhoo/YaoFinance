using Iris_project.Data;
using Iris_project.Models;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Expenses;

public enum ReceiptState
{
    /// <summary>这笔支出没有收据（手动录入）。</summary>
    None,

    /// <summary>收据存在，可以查看。</summary>
    Available,

    /// <summary>数据库里有收据路径，但图片文件已被删除。</summary>
    Deleted
}

public class IndexModel(FinanceDbContext db, ReceiptImageStore imageStore) : PageModel
{
    public IList<Expense> Expenses { get; private set; } = [];
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public int? Year { get; set; }
    [BindProperty(SupportsGet = true)] public int? Month { get; set; }
    public decimal MonthlyTotal { get; private set; }

    /// <summary>每笔支出的收据状态，按 Expense.Id 索引，供列表显示。</summary>
    public IReadOnlyDictionary<int, ReceiptState> ReceiptStates { get; private set; }
        = new Dictionary<int, ReceiptState>();

    public async Task OnGetAsync()
    {
        var now = DateTime.Today;
        var year = Year ?? now.Year;
        var month = Month ?? now.Month;
        var query = db.Expenses.AsNoTracking().Include(expense => expense.Account).AsQueryable();
        if (!string.IsNullOrWhiteSpace(Search))
        {
            var search = Search.Trim();
            query = query.Where(e => (e.Merchant != null && e.Merchant.Contains(search)) || e.Category.Contains(search) || (e.Description != null && e.Description.Contains(search)));
        }
        if (month is >= 1 and <= 12)
        {
            var start = new DateTime(year, month, 1);
            var end = start.AddMonths(1);
            MonthlyTotal = await db.Expenses.Where(e => e.Date >= start && e.Date < end).SumAsync(e => (decimal?)e.Amount) ?? 0;
            query = query.Where(e => e.Date >= start && e.Date < end);
        }
        Expenses = await query.OrderByDescending(e => e.Date).ThenByDescending(e => e.Id).ToListAsync();

        ReceiptStates = Expenses.ToDictionary(expense => expense.Id, ResolveReceiptState);
    }

    private ReceiptState ResolveReceiptState(Expense expense)
    {
        if (string.IsNullOrWhiteSpace(expense.ReceiptImagePath)) return ReceiptState.None;
        return imageStore.Exists(expense.ReceiptImagePath) ? ReceiptState.Available : ReceiptState.Deleted;
    }
}
