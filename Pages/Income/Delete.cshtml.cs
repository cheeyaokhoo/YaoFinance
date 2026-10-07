using Iris_project.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.Income;

public class DeleteModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Iris_project.Models.Income Income { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var item = await db.IncomeEntries.FindAsync(id);
        if (item is null) return NotFound();
        Income = item;
        await db.Entry(item).Reference(income => income.Account).LoadAsync();
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(int id)
    {
        var item = await db.IncomeEntries.FindAsync(id);
        if (item is not null) { db.IncomeEntries.Remove(item); await db.SaveChangesAsync(); }
        return RedirectToPage("Index");
    }
}
