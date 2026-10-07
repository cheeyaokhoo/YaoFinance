using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
namespace Iris_project.Pages.Investments;
public class EditModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Investment Investment { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(int id){var item=await db.Investments.FindAsync(id);if(item is null)return NotFound();Investment=item;return Page();}
    public async Task<IActionResult> OnPostAsync(int id){if(id!=Investment.Id)return BadRequest();if(!ModelState.IsValid)return Page();var item=await db.Investments.FindAsync(id);if(item is null)return NotFound();item.Name=Investment.Name;item.Institution=Investment.Institution;item.CurrentValue=Investment.CurrentValue;item.Notes=Investment.Notes;item.UpdatedAt=DateTime.UtcNow;await db.SaveChangesAsync();return RedirectToPage("Index");}
}
