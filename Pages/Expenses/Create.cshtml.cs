using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.Expenses;

public class CreateModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Expense Expense { get; set; } = new();
    public void OnGet() { }
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        db.Expenses.Add(Expense);
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
