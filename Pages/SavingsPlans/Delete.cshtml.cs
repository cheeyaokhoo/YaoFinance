using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.SavingsPlans;

public class DeleteModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public SavingsPlan Plan { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var item = await db.SavingsPlans.FindAsync(id);
        if (item is null) return NotFound();
        Plan = item;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var item = await db.SavingsPlans.FindAsync(id);
        if (item is not null)
        {
            db.SavingsPlans.Remove(item);
            await db.SaveChangesAsync();
        }
        return RedirectToPage("Index");
    }
}
