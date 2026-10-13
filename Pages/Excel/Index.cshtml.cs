using Iris_project.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages.Excel;

public class IndexModel(
    FinanceExcelExportService exports,
    ExcelImportService imports) : PageModel
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [BindProperty] public IFormFile? WorkbookFile { get; set; }
    [BindProperty] public string PreviewId { get; set; } = string.Empty;
    [BindProperty] public List<int> SelectedRowIds { get; set; } = [];
    [BindProperty] public bool Confirmed { get; set; }
    [BindProperty] public DateTime? PlanStartDate { get; set; }
    [BindProperty] public int? BudgetYear { get; set; }
    [BindProperty] public int? BudgetMonth { get; set; }

    [BindProperty(SupportsGet = true)] public int Year { get; set; } = DateTime.Today.Year;
    [BindProperty(SupportsGet = true)] public int Month { get; set; } = DateTime.Today.Month;
    public ExcelImportPreview? Preview { get; private set; }
    public string? ErrorMessage { get; private set; }
    public string? SuccessMessage { get; private set; }

    public void OnGet() { }

    public IActionResult OnGetTemplate() => File(exports.CreateTemplate(), ExcelContentType, "YaoFinance_Import_Template.xlsx");

    public async Task<IActionResult> OnGetExportTransactionsAsync(DateTime? from, DateTime? to, CancellationToken cancellationToken)
    {
        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
        {
            ErrorMessage = "The start date must be on or before the end date.";
            return Page();
        }
        var bytes = await exports.ExportTransactionsAsync(from, to, cancellationToken);
        return File(bytes, ExcelContentType, "YaoFinance_Transactions.xlsx");
    }

    public async Task<IActionResult> OnGetExportAccountsAsync(CancellationToken cancellationToken) =>
        File(await exports.ExportAccountsAsync(cancellationToken), ExcelContentType, "YaoFinance_Accounts.xlsx");

    public async Task<IActionResult> OnGetExportBudgetsAsync(CancellationToken cancellationToken)
    {
        if (Month is < 1 or > 12 || Year is < 2000 or > 9999)
        {
            ErrorMessage = "Choose a valid budget month and year.";
            return Page();
        }
        var bytes = await exports.ExportBudgetsAsync(Year, Month, cancellationToken);
        return File(bytes, ExcelContentType, $"YaoFinance_Budget_{Year:D4}-{Month:D2}.xlsx");
    }

    public async Task<IActionResult> OnGetExportAssetsAndLiabilitiesAsync(CancellationToken cancellationToken) =>
        File(await exports.ExportAssetsAndLiabilitiesAsync(cancellationToken), ExcelContentType, "YaoFinance_Assets_Investments_Liabilities.xlsx");

    public async Task<IActionResult> OnGetExportNetWorthAsync(CancellationToken cancellationToken) =>
        File(await exports.ExportNetWorthAsync(cancellationToken), ExcelContentType, "YaoFinance_NetWorth.xlsx");

    public async Task<IActionResult> OnPostUploadAsync(CancellationToken cancellationToken)
    {
        if (WorkbookFile is null || WorkbookFile.Length == 0)
        {
            ErrorMessage = "Choose an .xlsx file to preview.";
            return Page();
        }
        if (WorkbookFile.Length > 5 * 1024 * 1024)
        {
            ErrorMessage = "The upload must be 5 MB or smaller.";
            return Page();
        }

        try
        {
            await using var stream = new MemoryStream();
            await WorkbookFile.CopyToAsync(stream, cancellationToken);
            Preview = await imports.CreatePreviewAsync(stream.ToArray(), WorkbookFile.FileName, cancellationToken);
            PreviewId = Preview.Id;
            SelectedRowIds = Preview.Candidates.Where(item => item.IsSelectedByDefault).Select(item => item.Id).ToList();
            return Page();
        }
        catch (ExcelImportException exception)
        {
            ErrorMessage = exception.Message;
            return Page();
        }
    }

    public async Task<IActionResult> OnPostConfirmAsync(CancellationToken cancellationToken)
    {
        PreviewId = PreviewId.Trim();
        Preview = imports.GetPreview(PreviewId);
        if (Preview is null)
        {
            ErrorMessage = "The preview expired. Upload the workbook again to review it.";
            return Page();
        }
        if (!Confirmed)
        {
            ErrorMessage = "Confirm that you reviewed the selected rows before importing.";
            return Page();
        }
        try
        {
            var result = await imports.ConfirmAsync(PreviewId, SelectedRowIds, PlanStartDate, BudgetYear, BudgetMonth, cancellationToken);
            SuccessMessage = result.Message;
            Preview = null;
            return Page();
        }
        catch (ExcelImportException exception)
        {
            ErrorMessage = exception.Message;
            return Page();
        }
    }
}
