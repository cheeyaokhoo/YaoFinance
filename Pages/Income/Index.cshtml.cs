using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Income;

public class IndexModel(FinanceDbContext db) : PageModel
{
    public IList<Iris_project.Models.Income> IncomeEntries { get; private set; } = [];
    public decimal Total { get; private set; }

    public async Task OnGetAsync()
    {
        IncomeEntries = await db.IncomeEntries.AsNoTracking().Include(item => item.Account)
            .OrderByDescending(item => item.Date).ThenByDescending(item => item.Id).ToListAsync();
        Total = IncomeEntries.Sum(item => item.Amount);
    }
}
