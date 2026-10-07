using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
namespace Iris_project.Pages.Assets;
public class CreateModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public Asset Asset { get; set; } = new();
    public void OnGet() { }
    public async Task<IActionResult> OnPostAsync(){if(!ModelState.IsValid)return Page();db.Assets.Add(Asset);await db.SaveChangesAsync();return RedirectToPage("Index");}
}
