using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.Expenses;

public class DeleteModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Expense Expense { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var item = await db.Expenses.FindAsync(id);
        if (item is null) return NotFound();
        Expense = item;
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(int id)
    {
        var item = await db.Expenses.FindAsync(id);
        if (item is not null) { db.Expenses.Remove(item); await db.SaveChangesAsync(); }
        return RedirectToPage("Index");
    }
}
