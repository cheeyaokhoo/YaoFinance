using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Expenses;

public class IndexModel(FinanceDbContext db) : PageModel
{
    public IList<Expense> Expenses { get; private set; } = [];
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public int? Year { get; set; }
    [BindProperty(SupportsGet = true)] public int? Month { get; set; }
    public decimal MonthlyTotal { get; private set; }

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
    }
}
