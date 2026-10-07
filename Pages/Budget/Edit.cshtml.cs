using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Budget;

public class EditModel(FinanceDbContext db) : PageModel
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
        if (id != Budget.Id) return BadRequest();
        if (await db.Budgets.AnyAsync(item => item.Id != id && item.Year == Budget.Year && item.Month == Budget.Month && item.Category == Budget.Category)) ModelState.AddModelError("Budget.Category", "A budget already exists for this category and month.");
        if (!ModelState.IsValid) return Page();
        var item = await db.Budgets.FindAsync(id);
        if (item is null) return NotFound();
        item.Year = Budget.Year; item.Month = Budget.Month; item.Category = Budget.Category; item.PlannedAmount = Budget.PlannedAmount;
        await db.SaveChangesAsync();
        return RedirectToPage("Index", new { item.Year, item.Month });
    }
}
