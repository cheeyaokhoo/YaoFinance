using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
namespace Iris_project.Pages.Liabilities;
public class EditModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Liability Liability { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id){var item=await db.Liabilities.FindAsync(id);if(item is null)return NotFound();Liability=item;return Page();}
    public async Task<IActionResult> OnPostAsync(int id){if(id!=Liability.Id)return BadRequest();if(!ModelState.IsValid)return Page();var item=await db.Liabilities.FindAsync(id);if(item is null)return NotFound();item.Name=Liability.Name;item.Type=Liability.Type;item.CurrentBalance=Liability.CurrentBalance;item.Institution=Liability.Institution;item.Notes=Liability.Notes;item.UpdatedAt=DateTime.UtcNow;await db.SaveChangesAsync();return RedirectToPage("Index");}
}
