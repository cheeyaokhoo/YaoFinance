using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
namespace Iris_project.Pages.Assets;
public class EditModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Asset Asset { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id){var item=await db.Assets.FindAsync(id);if(item is null)return NotFound();Asset=item;return Page();}
    public async Task<IActionResult> OnPostAsync(int id){if(id!=Asset.Id)return BadRequest();if(!ModelState.IsValid)return Page();var item=await db.Assets.FindAsync(id);if(item is null)return NotFound();item.Name=Asset.Name;item.Type=Asset.Type;item.CurrentValue=Asset.CurrentValue;item.Institution=Asset.Institution;item.Notes=Asset.Notes;item.UpdatedAt=DateTime.UtcNow;await db.SaveChangesAsync();return RedirectToPage("Index");}
}
