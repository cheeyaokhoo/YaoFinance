using Iris_project.Data;
using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Controllers;

public class ReceiptsController(ReceiptImageStore files, FinanceDbContext db) : ControllerBase
{
    [HttpGet("/Receipts/{name}")]
    public async Task<IActionResult> Get(string name)
    {
        var path = "/Receipts/" + name;
        var file = files.Find(path);
        if (file == null || !await db.Expenses.AnyAsync(e => e.ReceiptImagePath == path)) return NotFound();
        return PhysicalFile(file, ReceiptImageValidator.ToContentType(Path.GetExtension(file)));
    }
}
