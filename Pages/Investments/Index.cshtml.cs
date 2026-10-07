using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
namespace Iris_project.Pages.Investments;
public class IndexModel(FinanceDbContext db) : PageModel
{
    public IList<Investment> Items { get; private set; } = [];
    public decimal Total => Items.Sum(item => item.CurrentValue);
    public async Task OnGetAsync() => Items = await db.Investments.AsNoTracking().OrderBy(item => item.Name).ToListAsync();
}
