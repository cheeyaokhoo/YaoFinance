using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
namespace Iris_project.Pages.Liabilities;
public class IndexModel(FinanceDbContext db) : PageModel
{
    public IList<Liability> Items { get; private set; } = [];
    public decimal Total => Items.Sum(item => item.CurrentBalance);
    public async Task OnGetAsync() => Items = await db.Liabilities.AsNoTracking().OrderBy(item => item.Name).ToListAsync();
}
