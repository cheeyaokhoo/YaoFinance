using Iris_project.Data;
using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Pages.RecurringTransactions;

public class DeleteModel(FinanceDbContext db) : PageModel
{
    [BindProperty] public RecurringTransaction Schedule { get; set; } = new();
    public bool HasHistory { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        var item = await db.RecurringTransactions.FindAsync([id], cancellationToken);
        if (item is null) return NotFound();
        Schedule = item;
        HasHistory = await db.RecurringTransactionOccurrences.AnyAsync(occurrence => occurrence.RecurringTransactionId == id, cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        var item = await db.RecurringTransactions.FindAsync([id], cancellationToken);
        if (item is null) return RedirectToPage("Index");
        if (await db.RecurringTransactionOccurrences.AnyAsync(occurrence => occurrence.RecurringTransactionId == id, cancellationToken))
        {
            Schedule = item;
            HasHistory = true;
            ModelState.AddModelError(string.Empty, "This schedule has posted occurrences. Deactivate it to preserve its posting history.");
            return Page();
        }

        db.RecurringTransactions.Remove(item);
        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage("Index");
    }
}
