using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
namespace Iris_project.Pages.Liabilities;
public class DeleteModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Liability Liability { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id){var item=await db.Liabilities.FindAsync(id);if(item is null)return NotFound();Liability=item;return Page();}
    public async Task<IActionResult> OnPostAsync(int id){var item=await db.Liabilities.FindAsync(id);if(item is not null){db.Liabilities.Remove(item);await db.SaveChangesAsync();}return RedirectToPage("Index");}
}
