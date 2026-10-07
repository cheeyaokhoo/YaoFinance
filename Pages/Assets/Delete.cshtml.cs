using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
namespace Iris_project.Pages.Assets;
public class DeleteModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Asset Asset { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id){var item=await db.Assets.FindAsync(id);if(item is null)return NotFound();Asset=item;return Page();}
    public async Task<IActionResult> OnPostAsync(int id){var item=await db.Assets.FindAsync(id);if(item is not null){db.Assets.Remove(item);await db.SaveChangesAsync();}return RedirectToPage("Index");}
}
