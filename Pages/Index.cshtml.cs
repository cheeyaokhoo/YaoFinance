using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages;

public class IndexModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Expenses/Index");
}
