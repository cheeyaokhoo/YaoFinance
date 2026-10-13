using ClosedXML.Excel;
using Iris_project.Data;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Services;

public class FinanceExcelExportService(
    FinanceDbContext db,
    AccountBalanceService accountBalances,
    BudgetCalculationService budgetCalculator,
    NetWorthService netWorthService)
{
    private const string MoneyFormat = "\"RM\" #,##0.00;[Red]-\"RM\" #,##0.00";

    public byte[] CreateTemplate()
    {
        using var workbook = new XLWorkbook();
        var instructions = workbook.Worksheets.Add("Instructions");
        instructions.Cell(1, 1).Value = "Yao Finance import template";
        instructions.Cell(2, 1).Value = "Enter one record per row below the exact column headers. Leave optional fields blank.";
        instructions.Cell(3, 1).Value = "Dates: use real Excel dates or yyyy-MM-dd / dd/MM/yyyy. Text dates use Malaysia day/month order.";
        instructions.Cell(4, 1).Value = "Amounts: enter numeric values, not text such as RM 10.00. Expenses, income and transfers must be positive.";
        instructions.Cell(5, 1).Value = "Account columns must match an existing account name or an account added in the Accounts sheet.";
        instructions.Cell(6, 1).Value = "Transfers are transfers between accounts; they are not income or expenses.";
        instructions.Cell(7, 1).Value = "Budget and SavingsPlans rows are plans only; they do not create transactions or change balances.";
        instructions.Cell(8, 1).Value = "Do not include passwords, login IDs, API keys or other secrets.";
        instructions.Cell(10, 1).Value = "Required fields by worksheet: Expenses Date, Amount, Account, Category; Income Date, Source, Amount, Account; Transfers Date, Amount, FromAccount, ToAccount; Accounts Name, Type, StartingBalance; Budgets Year, Month, Category, PlannedAmount; Assets Name, Type, CurrentValue; Investments Name, CurrentValue; Liabilities Name, Type, CurrentBalance; SavingsPlans Name, PlannedAmount, StartDate.";
        instructions.Column(1).Width = 110;
        instructions.Style.Alignment.WrapText = true;
        instructions.Row(1).Style.Font.Bold = true;
        instructions.Row(1).Style.Font.FontSize = 16;

        AddTemplateSheet(workbook, "Expenses", ["Date", "Amount", "Account", "Category", "SubCategory", "Merchant", "Description"]);
        AddTemplateSheet(workbook, "Income", ["Date", "Source", "Amount", "Account", "Description"]);
        AddTemplateSheet(workbook, "Transfers", ["Date", "Amount", "FromAccount", "ToAccount", "Description"]);
        AddTemplateSheet(workbook, "Accounts", ["Name", "Type", "Institution", "StartingBalance", "BalanceAdjustment", "Notes"]);
        AddTemplateSheet(workbook, "Budgets", ["Year", "Month", "Category", "PlannedAmount"]);
        AddTemplateSheet(workbook, "Assets", ["Name", "Type", "CurrentValue", "Institution", "Notes"]);
        AddTemplateSheet(workbook, "Investments", ["Name", "Institution", "CurrentValue", "Notes"]);
        AddTemplateSheet(workbook, "Liabilities", ["Name", "Type", "CurrentBalance", "Institution", "Notes"]);
        AddTemplateSheet(workbook, "SavingsPlans", ["Name", "PlanType", "PlannedAmount", "Frequency", "DayOfMonth", "StartDate", "EndDate", "Investment", "Institution", "Notes"]);
        return Save(workbook);
    }

    public async Task<byte[]> ExportTransactionsAsync(DateTime? from, DateTime? to, CancellationToken cancellationToken = default)
    {
        var workbook = new XLWorkbook();
        try
        {
            var rows = new List<TransactionExportRow>();
            var expenses = db.Expenses.AsNoTracking().Where(item => item.Type == "Expense");
            if (from.HasValue) expenses = expenses.Where(item => item.Date >= from.Value.Date);
            if (to.HasValue) expenses = expenses.Where(item => item.Date < to.Value.Date.AddDays(1));
            rows.AddRange(await expenses.Select(item => new TransactionExportRow(
                item.Date, "Expense", item.Description ?? item.Merchant ?? string.Empty,
                item.Category, item.Amount, item.Account!.Name, string.Empty)).ToListAsync(cancellationToken));

            var incomes = db.IncomeEntries.AsNoTracking().AsQueryable();
            if (from.HasValue) incomes = incomes.Where(item => item.Date >= from.Value.Date);
            if (to.HasValue) incomes = incomes.Where(item => item.Date < to.Value.Date.AddDays(1));
            rows.AddRange(await incomes.Select(item => new TransactionExportRow(
                item.Date, "Income", item.Source + (string.IsNullOrWhiteSpace(item.Description) ? string.Empty : " — " + item.Description),
                string.Empty, item.Amount, item.Account!.Name, string.Empty)).ToListAsync(cancellationToken));

            var transfers = db.Transfers.AsNoTracking().AsQueryable();
            if (from.HasValue) transfers = transfers.Where(item => item.Date >= from.Value.Date);
            if (to.HasValue) transfers = transfers.Where(item => item.Date < to.Value.Date.AddDays(1));
            rows.AddRange(await transfers.Select(item => new TransactionExportRow(
                item.Date, "Transfer", item.Description ?? string.Empty, string.Empty, item.Amount,
                item.FromAccount!.Name, item.ToAccount!.Name)).ToListAsync(cancellationToken));

            var sheet = workbook.Worksheets.Add("Transactions");
            var headers = new[] { "Date", "Type", "Description", "Category", "Amount", "Source account", "Destination account" };
            AddHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows.OrderBy(item => item.Date).ThenBy(item => item.Type))
            {
                sheet.Cell(row, 1).Value = item.Date.Date;
                SetText(sheet.Cell(row, 2), item.Type);
                SetText(sheet.Cell(row, 3), item.Description);
                SetText(sheet.Cell(row, 4), item.Category);
                sheet.Cell(row, 5).Value = item.Amount;
                SetText(sheet.Cell(row, 6), item.SourceAccount);
                SetText(sheet.Cell(row, 7), item.DestinationAccount);
                row++;
            }
            FormatDateAndMoney(sheet, 2, row - 1, 1, 5);
            FinishSheet(sheet, headers.Length, row - 1);
            return Save(workbook);
        }
        finally { workbook.Dispose(); }
    }

    public async Task<byte[]> ExportAccountsAsync(CancellationToken cancellationToken = default)
    {
        using var workbook = new XLWorkbook();
        var balances = await accountBalances.GetBalancesAsync(cancellationToken);
        var sheet = workbook.Worksheets.Add("Accounts");
        var headers = new[] { "Account", "Type", "Institution", "Starting balance", "Balance adjustment", "Current balance", "Status", "Notes" };
        AddHeader(sheet, headers);
        var row = 2;
        foreach (var entry in balances)
        {
            SetText(sheet.Cell(row, 1), entry.Account.Name);
            SetText(sheet.Cell(row, 2), entry.Account.Type);
            SetText(sheet.Cell(row, 3), entry.Account.Institution);
            sheet.Cell(row, 4).Value = entry.Account.StartingBalance;
            sheet.Cell(row, 5).Value = entry.Account.BalanceAdjustment;
            sheet.Cell(row, 6).Value = entry.CurrentBalance;
            SetText(sheet.Cell(row, 7), entry.Account.IsActive ? "Active" : "Archived");
            SetText(sheet.Cell(row, 8), entry.Account.Notes);
            row++;
        }
        FormatMoney(sheet, 2, row - 1, 4, 6);
        FinishSheet(sheet, headers.Length, row - 1);
        return Save(workbook);
    }

    public async Task<byte[]> ExportBudgetsAsync(int year, int month, CancellationToken cancellationToken = default)
    {
        using var workbook = new XLWorkbook();
        var rows = await budgetCalculator.GetMonthlyBudgetsAsync(year, month, cancellationToken);
        var sheet = workbook.Worksheets.Add("Budgets");
        var headers = new[] { "Year", "Month", "Category", "Planned amount", "Actual amount", "Remaining amount" };
        AddHeader(sheet, headers);
        var row = 2;
        foreach (var item in rows)
        {
            sheet.Cell(row, 1).Value = item.Year;
            sheet.Cell(row, 2).Value = item.Month;
            SetText(sheet.Cell(row, 3), item.Category);
            sheet.Cell(row, 4).Value = item.PlannedAmount;
            sheet.Cell(row, 5).Value = item.ActualAmount;
            sheet.Cell(row, 6).Value = item.Remaining;
            row++;
        }
        FormatMoney(sheet, 2, row - 1, 4, 6);
        FinishSheet(sheet, headers.Length, row - 1);
        return Save(workbook);
    }

    public async Task<byte[]> ExportAssetsAndLiabilitiesAsync(CancellationToken cancellationToken = default)
    {
        using var workbook = new XLWorkbook();
        var summary = await netWorthService.GetSummaryAsync(cancellationToken);
        var assets = workbook.Worksheets.Add("Assets");
        var assetHeaders = new[] { "Name", "Type", "Current value", "Institution", "Notes" };
        AddHeader(assets, assetHeaders);
        var row = 2;
        foreach (var item in summary.Assets)
        {
            SetText(assets.Cell(row, 1), item.Name); SetText(assets.Cell(row, 2), item.Type);
            assets.Cell(row, 3).Value = item.CurrentValue; SetText(assets.Cell(row, 4), item.Institution);
            SetText(assets.Cell(row, 5), item.Notes); row++;
        }
        FormatMoney(assets, 2, row - 1, 3, 3); FinishSheet(assets, assetHeaders.Length, row - 1);

        var investments = workbook.Worksheets.Add("Investments");
        var investmentHeaders = new[] { "Name", "Institution", "Current value", "Notes" };
        AddHeader(investments, investmentHeaders); row = 2;
        foreach (var item in summary.Investments)
        {
            SetText(investments.Cell(row, 1), item.Name); SetText(investments.Cell(row, 2), item.Institution);
            investments.Cell(row, 3).Value = item.CurrentValue; SetText(investments.Cell(row, 4), item.Notes); row++;
        }
        FormatMoney(investments, 2, row - 1, 3, 3); FinishSheet(investments, investmentHeaders.Length, row - 1);

        var liabilities = workbook.Worksheets.Add("Liabilities");
        var liabilityHeaders = new[] { "Name", "Type", "Current balance", "Institution", "Notes" };
        AddHeader(liabilities, liabilityHeaders); row = 2;
        foreach (var item in summary.Liabilities)
        {
            SetText(liabilities.Cell(row, 1), item.Name); SetText(liabilities.Cell(row, 2), item.Type);
            liabilities.Cell(row, 3).Value = item.CurrentBalance; SetText(liabilities.Cell(row, 4), item.Institution);
            SetText(liabilities.Cell(row, 5), item.Notes); row++;
        }
        FormatMoney(liabilities, 2, row - 1, 3, 3); FinishSheet(liabilities, liabilityHeaders.Length, row - 1);
        return Save(workbook);
    }

    public async Task<byte[]> ExportNetWorthAsync(CancellationToken cancellationToken = default)
    {
        using var workbook = new XLWorkbook();
        var summary = await netWorthService.GetSummaryAsync(cancellationToken);
        var sheet = workbook.Worksheets.Add("Net Worth");
        AddHeader(sheet, ["Financial position", "Amount"]);
        var rows = new (string Label, decimal Value)[]
        {
            ("Account balances", summary.AccountTotal),
            ("Assets", summary.AssetTotal),
            ("Investments", summary.InvestmentTotal),
            ("Total assets and investments", summary.AccountTotal + summary.AssetTotal + summary.InvestmentTotal),
            ("Liabilities", summary.LiabilityTotal),
            ("Net worth", summary.NetWorth)
        };
        var row = 2;
        foreach (var item in rows)
        {
            SetText(sheet.Cell(row, 1), item.Label); sheet.Cell(row, 2).Value = item.Value; row++;
        }
        FormatMoney(sheet, 2, row - 1, 2, 2);
        sheet.Row(row - 1).Style.Font.Bold = true;
        FinishSheet(sheet, 2, row - 1);
        return Save(workbook);
    }

    private static void AddTemplateSheet(XLWorkbook workbook, string name, string[] headers)
    {
        var sheet = workbook.Worksheets.Add(name);
        AddHeader(sheet, headers);
        sheet.Row(1).Style.Alignment.WrapText = true;
        sheet.Row(1).Height = 34;
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, 1, headers.Length).SetAutoFilter();
        sheet.Columns(1, headers.Length).AdjustToContents(12, 32);
    }

    private static void AddHeader(IXLWorksheet sheet, IReadOnlyList<string> headers)
    {
        for (var i = 0; i < headers.Count; i++) SetText(sheet.Cell(1, i + 1), headers[i]);
        var range = sheet.Range(1, 1, 1, headers.Count);
        range.Style.Font.Bold = true;
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Fill.BackgroundColor = XLColor.FromHtml("#176B50");
    }

    private static void FinishSheet(IXLWorksheet sheet, int columns, int lastRow)
    {
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, Math.Max(1, lastRow), columns).SetAutoFilter();
        sheet.Columns(1, columns).AdjustToContents(12, 36);
        sheet.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
    }

    private static void FormatDateAndMoney(IXLWorksheet sheet, int firstRow, int lastRow, int dateColumn, int amountColumn)
    {
        if (lastRow < firstRow) return;
        sheet.Range(firstRow, dateColumn, lastRow, dateColumn).Style.DateFormat.Format = "yyyy-mm-dd";
        sheet.Range(firstRow, amountColumn, lastRow, amountColumn).Style.NumberFormat.Format = MoneyFormat;
    }

    private static void FormatMoney(IXLWorksheet sheet, int firstRow, int lastRow, int firstColumn, int lastColumn)
    {
        if (lastRow >= firstRow) sheet.Range(firstRow, firstColumn, lastRow, lastColumn).Style.NumberFormat.Format = MoneyFormat;
    }

    private static void SetText(IXLCell cell, string? value)
    {
        cell.Value = value ?? string.Empty;
    }

    private static byte[] Save(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private sealed record TransactionExportRow(DateTime Date, string Type, string Description, string Category, decimal Amount, string SourceAccount, string DestinationAccount);
}
