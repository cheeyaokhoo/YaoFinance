using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.Budget;

public class DeleteModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Iris_project.Models.Budget Budget { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var item = await db.Budgets.FindAsync(id);
        if (item is null) return NotFound();
        Budget = item;
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(int id)
    {
        var item = await db.Budgets.FindAsync(id);
        if (item is not null) { db.Budgets.Remove(item); await db.SaveChangesAsync(); }
        return RedirectToPage("Index");
    }
}
