using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.Budget;

public class CreateModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Iris_project.Models.Budget Budget { get; set; } = new();
    public void OnGet() { }
    public async Task<IActionResult> OnPostAsync()
    {
        if (await db.Budgets.AnyAsync(item => item.Year == Budget.Year && item.Month == Budget.Month && item.Category == Budget.Category)) ModelState.AddModelError("Budget.Category", "A budget already exists for this category and month.");
        if (!ModelState.IsValid) return Page();
        db.Budgets.Add(Budget);
        await db.SaveChangesAsync();
        return RedirectToPage("Index", new { Budget.Year, Budget.Month });
    }
}
