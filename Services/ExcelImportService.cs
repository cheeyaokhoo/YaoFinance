using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Iris_project.Data;
using Iris_project.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Data.SqlClient;

namespace Iris_project.Services;

public enum ImportDuplicateStatus { None, Exact, Possible, Conflict }

public sealed class ExcelImportCandidate
{
    public int Id { get; init; }
    public string Worksheet { get; init; } = string.Empty;
    public int RowNumber { get; init; }
    public string RecordType { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public bool IsValid { get; set; } = true;
    public ImportDuplicateStatus DuplicateStatus { get; set; }
    public string? DuplicateMessage { get; set; }
    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];
    public object? Payload { get; init; }
    public string? AccountName { get; init; }
    public string? DestinationAccountName { get; init; }
    public bool IsSelectedByDefault => IsValid && DuplicateStatus == ImportDuplicateStatus.None
        && Payload is not ExcelImportService.BudgetImport { Year: null };
    public bool CanImport => IsValid && DuplicateStatus is ImportDuplicateStatus.None or ImportDuplicateStatus.Possible;
}

public sealed class ExcelImportPreview
{
    public string Id { get; init; } = string.Empty;
    public string Fingerprint { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public bool IsOriginalWorkbook { get; set; }
    public bool AlreadyImported { get; set; }
    public List<ExcelImportCandidate> Candidates { get; } = [];
    public List<string> Notices { get; } = [];
    public List<string> Errors { get; } = [];
    public bool RequiresPlanStartDate => Candidates.Any(item => item.CanImport && item.Payload is ExcelImportService.SavingsPlanImport { StartDate: null });
    public bool RequiresBudgetPeriod => Candidates.Any(item => item.CanImport && item.Payload is ExcelImportService.BudgetImport { Year: null });
}

public sealed record ExcelImportResult(int ImportedRows, string Message);

public sealed class ExcelImportException(string message) : Exception(message);

public sealed class ExcelImportService(
    FinanceDbContext db,
    IMemoryCache cache,
    IWebHostEnvironment environment)
{
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(30);
    private static readonly object WorkbookTempDirectoryLock = new();
    private const int MaxWorksheetRows = 20000;
    private const int MaxWorksheetColumns = 40;
    private const int MaxImportRows = 5000;

    private static readonly IReadOnlyDictionary<string, (string[] Headers, string[] Required)> Schemas =
        new Dictionary<string, (string[], string[])>(StringComparer.OrdinalIgnoreCase)
        {
            ["Expenses"] = (["Date", "Amount", "Account", "Category", "SubCategory", "Merchant", "Description"], ["Date", "Amount", "Account", "Category"]),
            ["Income"] = (["Date", "Source", "Amount", "Account", "Description"], ["Date", "Source", "Amount", "Account"]),
            ["Transfers"] = (["Date", "Amount", "FromAccount", "ToAccount", "Description"], ["Date", "Amount", "FromAccount", "ToAccount"]),
            ["Accounts"] = (["Name", "Type", "Institution", "StartingBalance", "BalanceAdjustment", "Notes"], ["Name", "Type", "StartingBalance"]),
            ["Budgets"] = (["Year", "Month", "Category", "PlannedAmount"], ["Year", "Month", "Category", "PlannedAmount"]),
            ["Assets"] = (["Name", "Type", "CurrentValue", "Institution", "Notes"], ["Name", "Type", "CurrentValue"]),
            ["Investments"] = (["Name", "Institution", "CurrentValue", "Notes"], ["Name", "CurrentValue"]),
            ["Liabilities"] = (["Name", "Type", "CurrentBalance", "Institution", "Notes"], ["Name", "Type", "CurrentBalance"]),
            ["SavingsPlans"] = (["Name", "PlanType", "PlannedAmount", "Frequency", "DayOfMonth", "StartDate", "EndDate", "Investment", "Institution", "Notes"], ["Name", "PlannedAmount", "StartDate"])
        };

    public async Task<ExcelImportPreview> CreatePreviewAsync(byte[] content, string fileName, CancellationToken cancellationToken = default)
    {
        if (content.Length is 0 or > 5 * 1024 * 1024) throw new ExcelImportException("The .xlsx file must be between 1 byte and 5 MB.");
        if (!fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) throw new ExcelImportException("Upload an .xlsx workbook. Older .xls and macro-enabled files are not supported.");
        ValidatePackage(content);

        var preview = new ExcelImportPreview
        {
            Id = Guid.NewGuid().ToString("N"),
            Fingerprint = Convert.ToHexString(SHA256.HashData(content)),
            FileName = Path.GetFileName(fileName)[..Math.Min(Path.GetFileName(fileName).Length, 200)]
        };

        try
        {
            ParseWorkbook(content, preview);
        }
        catch (ExcelImportException) { throw; }
        catch (Exception exception) when (exception is InvalidDataException or IOException or ArgumentException or FormatException)
        {
            throw new ExcelImportException("The uploaded file is not a readable .xlsx workbook. Open it in Excel and save it as .xlsx, then try again.");
        }
        catch (UnauthorizedAccessException)
        {
            throw new ExcelImportException("The application could not access its private Excel processing folder. Check that the application can write to its project data folder, then try again.");
        }

        if (preview.Candidates.Count > MaxImportRows)
            throw new ExcelImportException($"This workbook contains more than {MaxImportRows} importable or review rows. Split it into smaller workbooks and preview each batch separately.");

        preview.AlreadyImported = await db.ExcelImportBatches.AsNoTracking()
            .AnyAsync(item => item.Fingerprint == preview.Fingerprint, cancellationToken);
        await ClassifyDuplicatesAsync(preview, cancellationToken);
        if (preview.AlreadyImported)
        {
            preview.Notices.Add("This exact workbook file was already imported. It cannot be imported again.");
            foreach (var item in preview.Candidates)
            {
                item.DuplicateStatus = ImportDuplicateStatus.Exact;
                item.DuplicateMessage = "Same workbook fingerprint was imported before.";
            }
        }

        cache.Set(CacheKey(preview.Id), preview, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = PreviewLifetime,
            Size = 1
        });
        return preview;
    }

    private void ParseWorkbook(byte[] content, ExcelImportPreview preview)
    {
        // ClosedXML's OpenXML reader may create temporary package files. Some Windows
        // setups deny the process access to the user's global Temp folder, so route
        // those files through an app-private, ignored folder for the duration of parsing.
        var tempDirectory = Path.Combine(environment.ContentRootPath, ".runtime", "excel-import-temp");
        Directory.CreateDirectory(tempDirectory);

        lock (WorkbookTempDirectoryLock)
        {
            var previousTemp = Environment.GetEnvironmentVariable("TEMP");
            var previousTmp = Environment.GetEnvironmentVariable("TMP");
            var previousTmpDir = Environment.GetEnvironmentVariable("TMPDIR");
            try
            {
                Environment.SetEnvironmentVariable("TEMP", tempDirectory);
                Environment.SetEnvironmentVariable("TMP", tempDirectory);
                Environment.SetEnvironmentVariable("TMPDIR", tempDirectory);

                using var stream = new MemoryStream(content, writable: false);
                using var workbook = new XLWorkbook(stream);
                if (workbook.Worksheets.Count == 0) throw new ExcelImportException("The workbook has no worksheets.");
                foreach (var sheet in workbook.Worksheets)
                {
                    var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
                    var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
                    if (lastRow > MaxWorksheetRows || lastColumn > MaxWorksheetColumns)
                        throw new ExcelImportException($"Worksheet '{sheet.Name}' exceeds the supported size of {MaxWorksheetRows} rows and {MaxWorksheetColumns} columns.");
                }

                var originalSheets = new HashSet<string>(["Yao Budget", "Yao Finiancial Report", "Expenses"], StringComparer.OrdinalIgnoreCase);
                preview.IsOriginalWorkbook = workbook.Worksheets.Any(sheet => sheet.Name.Equals("Yao Budget", StringComparison.OrdinalIgnoreCase)
                    || sheet.Name.Equals("Yao Finiancial Report", StringComparison.OrdinalIgnoreCase));
                if (preview.IsOriginalWorkbook)
                {
                    var unsupported = workbook.Worksheets.Where(sheet => !originalSheets.Contains(sheet.Name)).Select(sheet => sheet.Name).ToList();
                    if (unsupported.Count > 0)
                        preview.Errors.Add("Unsupported worksheet name(s): " + string.Join(", ", unsupported) + ". Use the supplied Yao Finance template or the original three-sheet workbook.");
                    ParseOriginalWorkbook(workbook, preview);
                }
                else
                {
                    foreach (var sheet in workbook.Worksheets)
                    {
                        if (sheet.Name.Equals("Instructions", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!Schemas.ContainsKey(sheet.Name))
                        {
                            preview.Errors.Add($"Unsupported worksheet name '{sheet.Name}'. Use the downloadable template's exact worksheet names.");
                            continue;
                        }
                        ParseTemplateSheet(sheet, preview);
                    }
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("TEMP", previousTemp);
                Environment.SetEnvironmentVariable("TMP", previousTmp);
                Environment.SetEnvironmentVariable("TMPDIR", previousTmpDir);
            }
        }
    }

    public ExcelImportPreview? GetPreview(string id) => cache.TryGetValue(CacheKey(id), out ExcelImportPreview? preview) ? preview : null;

    public async Task<ExcelImportResult> ConfirmAsync(
        string previewId,
        IEnumerable<int> selectedIds,
        DateTime? planStartDate,
        int? budgetYear,
        int? budgetMonth,
        CancellationToken cancellationToken = default)
    {
        var preview = GetPreview(previewId) ?? throw new ExcelImportException("The preview expired. Upload the workbook again to review it.");
        if (preview.AlreadyImported) throw new ExcelImportException("This workbook was already imported.");
        if (preview.Errors.Count > 0) throw new ExcelImportException("Correct the workbook structure errors before importing.");

        var selected = selectedIds.Distinct().Select(id => preview.Candidates.FirstOrDefault(row => row.Id == id))
            .Where(row => row is { CanImport: true }).Cast<ExcelImportCandidate>().ToList();
        if (selected.Count == 0) throw new ExcelImportException("Select at least one valid row to import.");
        if (selected.Any(row => row.Payload is SavingsPlanImport { StartDate: null }) && !planStartDate.HasValue)
            throw new ExcelImportException("Choose a start date for the selected savings plans. The workbook does not specify when they begin.");
        if (selected.Any(row => row.Payload is BudgetImport { Year: null })
            && (budgetYear is < 2000 or > 9999 || budgetMonth is < 1 or > 12))
            throw new ExcelImportException("Choose the year and month for the selected monthly budget plans.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var imported = 0;
        try
        {
        if (await db.ExcelImportBatches.AnyAsync(item => item.Fingerprint == preview.Fingerprint, cancellationToken))
            throw new ExcelImportException("This workbook was imported while the preview was open. No rows were added.");

        var selectedAccountNames = selected.Where(row => row.Payload is AccountImport).Select(row => Normalize(row.Payload is AccountImport account ? account.Name : string.Empty)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownAccounts = await db.Accounts.ToDictionaryAsync(item => Normalize(item.Name), item => item, StringComparer.OrdinalIgnoreCase, cancellationToken);
        foreach (var item in selected.Where(row => row.Payload is AccountImport))
        {
            var data = (AccountImport)item.Payload!;
            if (knownAccounts.ContainsKey(Normalize(data.Name)))
                throw new ExcelImportException($"Account '{data.Name}' now exists. Refresh the preview; existing accounts are never overwritten.");
            var account = new Account
            {
                Name = data.Name, Type = data.Type, Institution = data.Institution,
                StartingBalance = data.StartingBalance, BalanceAdjustment = data.BalanceAdjustment,
                Notes = data.Notes, IsActive = true
            };
            db.Accounts.Add(account);
            knownAccounts[Normalize(data.Name)] = account;
        }
        await db.SaveChangesAsync(cancellationToken);

        imported = selected.Count(row => row.Payload is AccountImport);
        foreach (var row in selected.Where(item => item.Payload is not AccountImport))
        {
            var payload = row.Payload!;
            switch (payload)
            {
                case ExpenseImport expense:
                {
                    var account = ResolveAccount(knownAccounts, expense.Account, selectedAccountNames);
                    var exact = await db.Expenses.AnyAsync(item => item.Type == "Expense" && item.Date == expense.Date && item.Amount == expense.Amount && item.AccountId == account.Id && item.Category == expense.Category && item.SubCategory == expense.SubCategory && item.Merchant == expense.Merchant && item.Description == expense.Description, cancellationToken);
                    if (exact) throw new ExcelImportException($"Expense row {row.RowNumber} became an exact duplicate. No changes were committed.");
                    db.Expenses.Add(new Expense { Date = expense.Date, Amount = expense.Amount, Type = "Expense", AccountId = account.Id, Category = expense.Category, SubCategory = expense.SubCategory, Merchant = expense.Merchant, Description = expense.Description });
                    break;
                }
                case IncomeImport income:
                {
                    var account = ResolveAccount(knownAccounts, income.Account, selectedAccountNames);
                    var exact = await db.IncomeEntries.AnyAsync(item => item.Date == income.Date && item.Amount == income.Amount && item.AccountId == account.Id && item.Source == income.Source && item.Description == income.Description, cancellationToken);
                    if (exact) throw new ExcelImportException($"Income row {row.RowNumber} became an exact duplicate. No changes were committed.");
                    db.IncomeEntries.Add(new Income { Date = income.Date, Amount = income.Amount, AccountId = account.Id, Source = income.Source, Description = income.Description });
                    break;
                }
                case TransferImport transfer:
                {
                    var source = ResolveAccount(knownAccounts, transfer.FromAccount, selectedAccountNames);
                    var destination = ResolveAccount(knownAccounts, transfer.ToAccount, selectedAccountNames);
                    if (source.Id == destination.Id) throw new ExcelImportException($"Transfer row {row.RowNumber} uses the same source and destination account.");
                    var exact = await db.Transfers.AnyAsync(item => item.Date == transfer.Date && item.Amount == transfer.Amount && item.FromAccountId == source.Id && item.ToAccountId == destination.Id && item.Description == transfer.Description, cancellationToken);
                    if (exact) throw new ExcelImportException($"Transfer row {row.RowNumber} became an exact duplicate. No changes were committed.");
                    db.Transfers.Add(new Transfer { Date = transfer.Date, Amount = transfer.Amount, FromAccountId = source.Id, ToAccountId = destination.Id, Description = transfer.Description });
                    break;
                }
                case BudgetImport budget:
                {
                    var year = budget.Year ?? budgetYear!.Value;
                    var month = budget.Month ?? budgetMonth!.Value;
                    if (await db.Budgets.AnyAsync(item => item.Year == year && item.Month == month && item.Category == budget.Category, cancellationToken))
                        throw new ExcelImportException($"Budget row {row.RowNumber} conflicts with an existing category for that month. No existing budget was changed.");
                    db.Budgets.Add(new Budget { Year = year, Month = month, Category = budget.Category, PlannedAmount = budget.PlannedAmount });
                    break;
                }
                case AssetImport asset:
                    if (await db.Assets.AnyAsync(item => item.Name == asset.Name, cancellationToken)) throw new ExcelImportException($"Asset '{asset.Name}' now exists. Refresh the preview.");
                    db.Assets.Add(new Asset { Name = asset.Name, Type = asset.Type, CurrentValue = asset.CurrentValue, Institution = asset.Institution, Notes = asset.Notes });
                    break;
                case InvestmentImport investment:
                    if (await db.Investments.AnyAsync(item => item.Name == investment.Name, cancellationToken)) throw new ExcelImportException($"Investment '{investment.Name}' now exists. Refresh the preview.");
                    db.Investments.Add(new Investment { Name = investment.Name, CurrentValue = investment.CurrentValue, Institution = investment.Institution, Notes = investment.Notes });
                    break;
                case LiabilityImport liability:
                    if (await db.Liabilities.AnyAsync(item => item.Name == liability.Name, cancellationToken)) throw new ExcelImportException($"Liability '{liability.Name}' now exists. Refresh the preview.");
                    db.Liabilities.Add(new Liability { Name = liability.Name, Type = liability.Type, CurrentBalance = liability.CurrentBalance, Institution = liability.Institution, Notes = liability.Notes });
                    break;
                case SavingsPlanImport plan:
                {
                    var startDate = plan.StartDate ?? planStartDate!.Value.Date;
                    if (plan.EndDate.HasValue && plan.EndDate.Value.Date < startDate) throw new ExcelImportException($"Savings plan '{plan.Name}' ends before it starts.");
                    if (await db.SavingsPlans.AnyAsync(item => item.Name == plan.Name && item.PlannedAmount == plan.PlannedAmount && item.DayOfMonth == plan.DayOfMonth && item.StartDate == startDate, cancellationToken))
                        throw new ExcelImportException($"Savings plan '{plan.Name}' is already present. Refresh the preview.");
                    var linkedInvestmentName = plan.Investment ?? plan.Name;
                    var investmentId = await db.Investments.Where(item => item.Name == linkedInvestmentName).Select(item => (int?)item.Id).FirstOrDefaultAsync(cancellationToken);
                    db.SavingsPlans.Add(new SavingsPlan { Name = plan.Name, PlanType = plan.PlanType, PlannedAmount = plan.PlannedAmount, Frequency = "Monthly", DayOfMonth = plan.DayOfMonth, StartDate = startDate, EndDate = plan.EndDate, InvestmentId = investmentId, Institution = plan.Institution, Notes = plan.Notes });
                    break;
                }
            }
            imported++;
        }

        db.ExcelImportBatches.Add(new ExcelImportBatch
        {
            Fingerprint = preview.Fingerprint,
            FileName = preview.FileName,
            ImportedRows = imported,
            ImportedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsConstraintViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new ExcelImportException("A duplicate account, budget or import batch was added during review. The entire batch was rolled back.");
        }
        cache.Remove(CacheKey(preview.Id));
        return new ExcelImportResult(imported, $"Imported {imported} row(s). Existing records were not overwritten.");
    }

    private void ParseTemplateSheet(IXLWorksheet sheet, ExcelImportPreview preview)
    {
        var (headers, required) = Schemas[sheet.Name];
        var headerCells = sheet.Row(1).CellsUsed();
        var positions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        foreach (var cell in headerCells)
        {
            var title = cell.GetString().Trim();
            if (cell.HasFormula) errors.Add($"Header {cell.Address} must be plain text.");
            else if (!headers.Contains(title, StringComparer.OrdinalIgnoreCase)) errors.Add($"Unsupported column header '{title}' in worksheet '{sheet.Name}'.");
            else if (!positions.TryAdd(title, cell.Address.ColumnNumber)) errors.Add($"Column '{title}' appears more than once.");
        }
        foreach (var requiredHeader in required)
            if (!positions.ContainsKey(requiredHeader)) errors.Add($"Required column '{requiredHeader}' is missing from worksheet '{sheet.Name}'.");
        if (errors.Count > 0)
        {
            var invalid = NewCandidate(preview, sheet.Name, 1, sheet.Name, "Worksheet headers need correction", null);
            Invalidate(invalid, errors);
            return;
        }

        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            var row = sheet.Row(rowNumber);
            if (!row.Cells(1, Math.Max(1, sheet.LastColumnUsed()?.ColumnNumber() ?? 1)).Any(cell => !cell.IsEmpty())) continue;
            var cellErrors = new List<string>();
            string Value(string name) => positions.TryGetValue(name, out var column) ? ReadText(sheet.Cell(rowNumber, column), cellErrors, name) : string.Empty;
            decimal? Amount(string name, bool requiredAmount = true, bool allowNegative = false)
            {
                var value = positions.TryGetValue(name, out var column) ? sheet.Cell(rowNumber, column) : null;
                if (value is null || value.IsEmpty()) return requiredAmount ? null : 0m;
                if (value.HasFormula) { cellErrors.Add($"{name} must be a value, not a formula."); return null; }
                if (value.TryGetValue<decimal>(out var number))
                {
                    if ((!allowNegative && number < 0) || (requiredAmount && number <= 0)) cellErrors.Add($"{name} must be {(allowNegative ? "a valid amount" : requiredAmount ? "greater than zero" : "zero or greater")}.");
                    if (number > 999999999.99m || number < -999999999.99m) cellErrors.Add($"{name} exceeds the supported amount range.");
                    if (decimal.Round(number, 2) != number) cellErrors.Add($"{name} may have no more than two decimal places.");
                    return number;
                }
                var raw = value.GetString().Trim();
                if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out number)
                    || decimal.TryParse(raw, NumberStyles.Number, CultureInfo.GetCultureInfo("en-MY"), out number))
                {
                    if ((!allowNegative && number < 0) || (requiredAmount && number <= 0)) cellErrors.Add($"{name} must be {(allowNegative ? "a valid amount" : requiredAmount ? "greater than zero" : "zero or greater")}.");
                    if (number > 999999999.99m || number < -999999999.99m) cellErrors.Add($"{name} exceeds the supported amount range.");
                    if (decimal.Round(number, 2) != number) cellErrors.Add($"{name} may have no more than two decimal places.");
                    return number;
                }
                cellErrors.Add($"{name} must be a numeric Excel value.");
                return null;
            }
            DateTime? Date(string name)
            {
                var value = positions.TryGetValue(name, out var column) ? sheet.Cell(rowNumber, column) : null;
                if (value is null || value.IsEmpty()) { cellErrors.Add($"{name} is required."); return null; }
                if (value.HasFormula) { cellErrors.Add($"{name} must be a date value, not a formula."); return null; }
                if (value.TryGetValue<DateTime>(out var date)) return date.Date;
                var raw = value.GetString().Trim();
                foreach (var format in new[] { "yyyy-MM-dd", "dd/MM/yyyy" })
                    if (DateTime.TryParseExact(raw, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return date.Date;
                cellErrors.Add($"{name} must be an Excel date, yyyy-MM-dd, or dd/MM/yyyy.");
                return null;
            }
            void RequiredText(string name, int maxLength)
            {
                var value = Value(name);
                if (string.IsNullOrWhiteSpace(value)) cellErrors.Add($"{name} is required.");
                else if (value.Length > maxLength) cellErrors.Add($"{name} exceeds {maxLength} characters.");
            }

            ExcelImportCandidate candidate;
            switch (sheet.Name)
            {
                case "Expenses":
                {
                    var date = Date("Date"); var amount = Amount("Amount"); var account = Value("Account"); var category = Value("Category");
                    RequiredText("Account", 100); RequiredText("Category", 100);
                    var data = new ExpenseImport(date ?? default, amount ?? 0, account, category, EmptyToNull(Value("SubCategory")), EmptyToNull(Value("Merchant")), EmptyToNull(Value("Description")));
                    candidate = NewCandidate(preview, sheet.Name, rowNumber, "Expense", $"{data.Date:yyyy-MM-dd} · {data.Category} · RM {data.Amount:N2}", data, data.Account);
                    break;
                }
                case "Income":
                {
                    var date = Date("Date"); var amount = Amount("Amount"); var account = Value("Account"); var source = Value("Source");
                    RequiredText("Account", 100); RequiredText("Source", 150);
                    var data = new IncomeImport(date ?? default, amount ?? 0, account, source, EmptyToNull(Value("Description")));
                    candidate = NewCandidate(preview, sheet.Name, rowNumber, "Income", $"{data.Date:yyyy-MM-dd} · {data.Source} · RM {data.Amount:N2}", data, data.Account);
                    break;
                }
                case "Transfers":
                {
                    var date = Date("Date"); var amount = Amount("Amount"); var from = Value("FromAccount"); var to = Value("ToAccount");
                    RequiredText("FromAccount", 100); RequiredText("ToAccount", 100);
                    if (!string.IsNullOrWhiteSpace(from) && Normalize(from) == Normalize(to)) cellErrors.Add("FromAccount and ToAccount must be different accounts.");
                    var data = new TransferImport(date ?? default, amount ?? 0, from, to, EmptyToNull(Value("Description")));
                    candidate = NewCandidate(preview, sheet.Name, rowNumber, "Transfer", $"{data.Date:yyyy-MM-dd} · {data.FromAccount} → {data.ToAccount} · RM {data.Amount:N2}", data, data.FromAccount, data.ToAccount);
                    break;
                }
                case "Accounts":
                {
                    var name = Value("Name"); var type = Value("Type"); var starting = Amount("StartingBalance", requiredAmount: false); var adjustment = Amount("BalanceAdjustment", requiredAmount: false, allowNegative: true);
                    RequiredText("Name", 100); RequiredText("Type", 40);
                    if (positions.TryGetValue("StartingBalance", out var startingColumn) && sheet.Cell(rowNumber, startingColumn).IsEmpty()) cellErrors.Add("StartingBalance is required (enter 0 if unknown).");
                    var data = new AccountImport(name, type, EmptyToNull(Value("Institution")), starting ?? 0, adjustment ?? 0, EmptyToNull(Value("Notes")));
                    candidate = NewCandidate(preview, sheet.Name, rowNumber, "Account", $"{data.Name} · {data.Type} · RM {data.StartingBalance:N2}", data);
                    break;
                }
                case "Budgets":
                {
                    var year = ParseInt(Value("Year"), "Year", cellErrors, 2000, 9999); var month = ParseInt(Value("Month"), "Month", cellErrors, 1, 12); var category = Value("Category"); var amount = Amount("PlannedAmount", requiredAmount: false);
                    RequiredText("Category", 100);
                    if (positions.TryGetValue("PlannedAmount", out var plannedAmountColumn) && sheet.Cell(rowNumber, plannedAmountColumn).IsEmpty()) cellErrors.Add("PlannedAmount is required.");
                    if (amount < 0) cellErrors.Add("PlannedAmount must be zero or greater.");
                    var data = new BudgetImport(year, month, category, amount ?? 0);
                    candidate = NewCandidate(preview, sheet.Name, rowNumber, "Budget", $"{data.Year}/{data.Month} · {data.Category} · RM {data.PlannedAmount:N2}", data);
                    break;
                }
                case "Assets":
                {
                    var name = Value("Name"); var type = Value("Type"); var amount = Amount("CurrentValue", requiredAmount: false);
                    RequiredText("Name", 150); RequiredText("Type", 50); if (amount < 0) cellErrors.Add("CurrentValue must be zero or greater.");
                    if (positions.TryGetValue("CurrentValue", out var currentColumn) && sheet.Cell(rowNumber, currentColumn).IsEmpty()) cellErrors.Add("CurrentValue is required (enter 0 if unknown).");
                    var data = new AssetImport(name, type, amount ?? 0, EmptyToNull(Value("Institution")), EmptyToNull(Value("Notes")));
                    candidate = NewCandidate(preview, sheet.Name, rowNumber, "Asset", $"{data.Name} · RM {data.CurrentValue:N2}", data);
                    break;
                }
                case "Investments":
                {
                    var name = Value("Name"); var amount = Amount("CurrentValue", requiredAmount: false);
                    RequiredText("Name", 150); if (amount < 0) cellErrors.Add("CurrentValue must be zero or greater.");
                    if (positions.TryGetValue("CurrentValue", out var currentColumn) && sheet.Cell(rowNumber, currentColumn).IsEmpty()) cellErrors.Add("CurrentValue is required (enter 0 if unknown).");
                    var data = new InvestmentImport(name, EmptyToNull(Value("Institution")), amount ?? 0, EmptyToNull(Value("Notes")));
                    candidate = NewCandidate(preview, sheet.Name, rowNumber, "Investment", $"{data.Name} · RM {data.CurrentValue:N2}", data);
                    break;
                }
                case "Liabilities":
                {
                    var name = Value("Name"); var type = Value("Type"); var amount = Amount("CurrentBalance", requiredAmount: false);
                    RequiredText("Name", 150); RequiredText("Type", 50); if (amount < 0) cellErrors.Add("CurrentBalance must be zero or greater.");
                    if (positions.TryGetValue("CurrentBalance", out var currentColumn) && sheet.Cell(rowNumber, currentColumn).IsEmpty()) cellErrors.Add("CurrentBalance is required (enter 0 if unknown).");
                    var data = new LiabilityImport(name, type, amount ?? 0, EmptyToNull(Value("Institution")), EmptyToNull(Value("Notes")));
                    candidate = NewCandidate(preview, sheet.Name, rowNumber, "Liability", $"{data.Name} · RM {data.CurrentBalance:N2}", data);
                    break;
                }
                case "SavingsPlans":
                {
                    var name = Value("Name"); var planType = EmptyToNull(Value("PlanType")) ?? "Investment"; var amount = Amount("PlannedAmount"); var frequency = EmptyToNull(Value("Frequency")) ?? "Monthly";
                    var day = ParseOptionalInt(Value("DayOfMonth"), "DayOfMonth", cellErrors, 1, 31); var start = Date("StartDate"); var endText = Value("EndDate"); DateTime? end = string.IsNullOrWhiteSpace(endText) ? null : ParseDateText(endText, "EndDate", cellErrors);
                    RequiredText("Name", 150); if (!string.Equals(frequency, "Monthly", StringComparison.OrdinalIgnoreCase)) cellErrors.Add("Frequency must be Monthly.");
                    var data = new SavingsPlanImport(name, planType, amount ?? 0, day, start, end, EmptyToNull(Value("Investment")), EmptyToNull(Value("Institution")), EmptyToNull(Value("Notes")));
                    candidate = NewCandidate(preview, sheet.Name, rowNumber, "Savings plan", $"{data.Name} · RM {data.PlannedAmount:N2} monthly", data);
                    break;
                }
                default: continue;
            }
            cellErrors.AddRange(PayloadLengthErrors(candidate.Payload));
            if (cellErrors.Count > 0) Invalidate(candidate, cellErrors);
        }
    }

    private void ParseOriginalWorkbook(XLWorkbook workbook, ExcelImportPreview preview)
    {
        var budgetSheet = workbook.Worksheets.FirstOrDefault(item => item.Name.Equals("Yao Budget", StringComparison.OrdinalIgnoreCase));
        if (budgetSheet is not null) ParseOriginalBudget(budgetSheet, preview);
        var report = workbook.Worksheets.FirstOrDefault(item => item.Name.Equals("Yao Finiancial Report", StringComparison.OrdinalIgnoreCase));
        if (report is not null) ParseOriginalReport(report, preview);
        var expenses = workbook.Worksheets.FirstOrDefault(item => item.Name.Equals("Expenses", StringComparison.OrdinalIgnoreCase));
        if (expenses is not null)
        {
            if ((expenses.LastRowUsed()?.RowNumber() ?? 0) <= 1)
                preview.Notices.Add("The original Expenses worksheet is empty; there are no historical expense rows to import from it.");
            else
                ParseTemplateSheet(expenses, preview);
        }
        preview.Notices.Add("Login, account-reference, and other non-financial reference columns are ignored. No credentials are imported.");
    }

    private void ParseOriginalBudget(IXLWorksheet sheet, ExcelImportPreview preview)
    {
        var section = string.Empty;
        var incomeRows = 0;
        for (var row = 1; row <= (sheet.LastRowUsed()?.RowNumber() ?? 0); row++)
        {
            var label = sheet.Cell(row, 1).GetString().Trim();
            if (label.Contains("每月收入", StringComparison.Ordinal)) { section = "income"; continue; }
            if (label.Contains("每月儲蓄", StringComparison.Ordinal) || label.Contains("每月储蓄", StringComparison.Ordinal)) { section = "savings"; continue; }
            if (label.Contains("每月支出", StringComparison.Ordinal)) { section = "budget"; continue; }
            var valueCell = sheet.Cell(row, 2);
            if (string.IsNullOrWhiteSpace(label) || valueCell.IsEmpty() || valueCell.HasFormula || !valueCell.TryGetValue<decimal>(out var amount)) continue;
            if (amount <= 0) continue;
            if (section == "income")
            {
                incomeRows++;
                var plannedIncome = NewCandidate(preview, sheet.Name, row, "Planned income", $"{label} · planning only", null);
                Invalidate(plannedIncome, ["The original sheet contains planned income, not dated income transactions; it was not imported."]);
                continue;
            }
            if (section == "savings")
            {
                var note = sheet.Cell(row, 3).GetString().Trim();
                var dayMatch = Regex.Match(note, @"\b(?<day>\d{1,2})(?:st|nd|rd|th)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                int? day = dayMatch.Success && int.TryParse(dayMatch.Groups["day"].Value, out var parsedDay) && parsedDay is >= 1 and <= 31 ? parsedDay : null;
                var name = CleanOriginalName(label);
                var data = new SavingsPlanImport(name, "Investment", amount, day, null, null, null, InstitutionFromName(name), EmptyToNull(note));
                var candidate = NewCandidate(preview, sheet.Name, row, "Savings plan", $"{name} · RM {amount:N2} monthly", data);
                candidate.Warnings.Add("This is a planned monthly allocation, not a posted transaction. Choose an explicit plan start date before importing.");
                continue;
            }
            if (section == "budget")
            {
                var data = new BudgetImport(null, null, label, amount);
                var candidate = NewCandidate(preview, sheet.Name, row, "Budget", $"{label} · RM {amount:N2} monthly", data);
                candidate.Warnings.Add("This is a planned monthly amount, not an expense. Choose a year and month before importing.");
            }
        }
        if (incomeRows > 0) preview.Notices.Add($"{incomeRows} planned income line(s) on Yao Budget were not imported as income transactions.");
        preview.Notices.Add("The original budget sheet has no effective period for its monthly expense plans. Those rows require an explicit year/month selection and are unchecked by default.");
    }

    private void ParseOriginalReport(IXLWorksheet sheet, ExcelImportPreview preview)
    {
        var unsupportedValues = 0;
        for (var row = 1; row <= (sheet.LastRowUsed()?.RowNumber() ?? 0); row++)
        {
            var sourceName = sheet.Cell(row, 1).GetString().Trim();
            var valueCell = sheet.Cell(row, 2);
            if (string.IsNullOrWhiteSpace(sourceName)) continue;
            if (valueCell.HasFormula) continue;
            if (valueCell.IsEmpty())
            {
                if (LooksLikeHolding(sourceName))
                {
                    var missing = NewCandidate(preview, sheet.Name, row, "Unvalued holding", CleanOriginalName(sourceName), null);
                    Invalidate(missing, ["This holding has no numeric current value in the workbook; it was not imported."]);
                }
                continue;
            }
            if (!valueCell.TryGetValue<decimal>(out var amount))
            {
                if (LooksLikeHolding(sourceName))
                {
                    var note = NewCandidate(preview, sheet.Name, row, "Reference / contribution note", CleanOriginalName(sourceName), null);
                    Invalidate(note, ["This cell is a text reference or contribution note, not a current valuation. It was not imported from the financial report."]);
                }
                continue;
            }
            if (amount < 0)
            {
                unsupportedValues++;
                var invalidValue = NewCandidate(preview, sheet.Name, row, "Unmapped financial value", "Negative source value requires review", null);
                Invalidate(invalidValue, [$"Row {row} ('{sourceName}') contains a value that is not supported for the matched record type."]);
                continue;
            }
            var name = CleanOriginalName(sourceName);
            if (string.IsNullOrWhiteSpace(name)) { unsupportedValues++; continue; }

            if (Regex.IsMatch(name, @"^(UOB|HLB|PBB)\s+Saving$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                || Regex.IsMatch(name, @"^UOB\s+FD$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                var type = name.EndsWith("FD", StringComparison.OrdinalIgnoreCase) ? "Fixed Deposit" : "Bank";
                var data = new AccountImport(name, type, InstitutionFromName(name), amount, 0, "Imported as a starting-balance snapshot; no historical transactions were inferred.");
                var candidate = NewCandidate(preview, sheet.Name, row, "Account", $"{name} · RM {amount:N2}", data);
                candidate.Warnings.Add("The workbook provides a balance snapshot only; no account transaction history is created.");
                continue;
            }
            if (name.Contains("Allianz", StringComparison.OrdinalIgnoreCase))
            {
                NewCandidate(preview, sheet.Name, row, "Asset", $"{name} · RM {amount:N2}", new AssetImport(name, "Insurance", amount, "Allianz", null));
                continue;
            }
            if (name.Contains("Gold", StringComparison.OrdinalIgnoreCase) || name.Contains("金", StringComparison.Ordinal))
            {
                NewCandidate(preview, sheet.Name, row, "Asset", $"{name} · RM {amount:N2}", new AssetImport(name, "Gold", amount, null, null));
                continue;
            }
            if (Regex.IsMatch(name, @"\bAxia\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                NewCandidate(preview, sheet.Name, row, "Asset", $"{name} · RM {amount:N2}", new AssetImport(name, "Vehicle", amount, null, null));
                continue;
            }
            if (name.Contains("Public Mutual", StringComparison.OrdinalIgnoreCase)
                || name.Contains("e Cash Deposit", StringComparison.OrdinalIgnoreCase)
                || name.Contains("EPF", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Manulife", StringComparison.OrdinalIgnoreCase)
                || name.Contains("CGS Share", StringComparison.OrdinalIgnoreCase))
            {
                var institution = InstitutionFromName(name);
                NewCandidate(preview, sheet.Name, row, "Investment", $"{name} · RM {amount:N2}", new InvestmentImport(name, institution, amount, null));
                continue;
            }
            unsupportedValues++;
            var unmapped = NewCandidate(preview, sheet.Name, row, "Unmapped financial value", "Source value requires manual mapping", null);
            Invalidate(unmapped, [$"Row {row} ('{name}') has no reliable Account, Asset or Investment mapping and was not imported."]);
        }
        if (unsupportedValues > 0) preview.Notices.Add($"{unsupportedValues} numeric value(s) in the original financial report had no reliable model mapping and were not imported.");
        preview.Notices.Add("Named account balances, investment valuations and assets are previewed as separate records. Total formulas and unlabeled liability totals are not imported as records.");
    }

    private async Task ClassifyDuplicatesAsync(ExcelImportPreview preview, CancellationToken cancellationToken)
    {
        var accounts = await db.Accounts.AsNoTracking().ToListAsync(cancellationToken);
        var accountIds = accounts.ToDictionary(item => Normalize(item.Name), item => item.Id, StringComparer.OrdinalIgnoreCase);
        var accountCandidates = preview.Candidates.Where(item => item.Payload is AccountImport).ToList();
        foreach (var candidate in accountCandidates)
        {
            var data = (AccountImport)candidate.Payload!;
            var existing = accounts.FirstOrDefault(item => Normalize(item.Name).Equals(Normalize(data.Name), StringComparison.OrdinalIgnoreCase));
            if (existing is null) continue;
            var exact = existing.Type == data.Type && existing.Institution == data.Institution && existing.StartingBalance == data.StartingBalance && existing.BalanceAdjustment == data.BalanceAdjustment;
            MarkDuplicate(candidate, exact ? ImportDuplicateStatus.Exact : ImportDuplicateStatus.Conflict,
                exact ? "An account with the same name and values already exists." : "An account with this name already exists; it will not be overwritten.");
        }

        foreach (var group in accountCandidates.Where(item => item.IsValid).GroupBy(item => Normalize(((AccountImport)item.Payload!).Name), StringComparer.OrdinalIgnoreCase))
        {
            var rows = group.ToList();
            if (rows.Count < 2) continue;
            var first = (AccountImport)rows[0].Payload!;
            foreach (var duplicate in rows.Skip(1))
            {
                var data = (AccountImport)duplicate.Payload!;
                var exact = data == first;
                MarkDuplicate(duplicate, exact ? ImportDuplicateStatus.Exact : ImportDuplicateStatus.Conflict,
                    exact ? "The same account appears more than once in this workbook." : "This account name appears more than once with different values.");
            }
        }

        string? AccountKey(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var key = Normalize(name);
            if (accountIds.TryGetValue(key, out var id)) return "id:" + id;
            if (accountCandidates.Any(item => Normalize(((AccountImport)item.Payload!).Name) == key && item.IsValid)) return "new:" + key;
            return null;
        }

        var expenseCoreKeys = new HashSet<string>(StringComparer.Ordinal);
        var expenseFullKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in await db.Expenses.AsNoTracking().Where(item => item.Type == "Expense").ToListAsync(cancellationToken))
        {
            var core = TransactionCoreKey("Expense", item.Date, item.Amount, $"id:{item.AccountId}");
            expenseCoreKeys.Add(core);
            expenseFullKeys.Add($"{core}|{Normalize(item.Category)}|{Normalize(item.SubCategory)}|{Normalize(item.Merchant)}|{Normalize(item.Description)}");
        }
        var incomeCoreKeys = new HashSet<string>(StringComparer.Ordinal);
        var incomeFullKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in await db.IncomeEntries.AsNoTracking().ToListAsync(cancellationToken))
        {
            var core = TransactionCoreKey("Income", item.Date, item.Amount, $"id:{item.AccountId}");
            incomeCoreKeys.Add(core);
            incomeFullKeys.Add($"{core}|{Normalize(item.Source)}|{Normalize(item.Description)}");
        }
        var transferCoreKeys = new HashSet<string>(StringComparer.Ordinal);
        var transferFullKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in await db.Transfers.AsNoTracking().ToListAsync(cancellationToken))
        {
            var core = $"Transfer|{item.Date:yyyyMMdd}|{MoneyKey(item.Amount)}|id:{item.FromAccountId}|id:{item.ToAccountId}";
            transferCoreKeys.Add(core);
            transferFullKeys.Add($"{core}|{Normalize(item.Description)}");
        }
        var budgets = await db.Budgets.AsNoTracking().ToListAsync(cancellationToken);
        var existingAssets = await db.Assets.AsNoTracking().ToListAsync(cancellationToken);
        var existingInvestments = await db.Investments.AsNoTracking().ToListAsync(cancellationToken);
        var existingLiabilities = await db.Liabilities.AsNoTracking().ToListAsync(cancellationToken);
        var existingPlans = await db.SavingsPlans.AsNoTracking().ToListAsync(cancellationToken);

        foreach (var candidate in preview.Candidates)
        {
            if (!candidate.IsValid || candidate.Payload is AccountImport) continue;
            if (accounts.Any(a => !a.IsActive && (Normalize(a.Name) == Normalize(candidate.AccountName ?? "") || Normalize(a.Name) == Normalize(candidate.DestinationAccountName ?? ""))))
                Invalidate(candidate, ["Cannot post to an archived account."]);
            if (candidate.AccountName is not null && AccountKey(candidate.AccountName) is null)
                Invalidate(candidate, [$"Account '{candidate.AccountName}' does not exist and is not included in the Accounts worksheet."]);
            if (candidate.DestinationAccountName is not null && AccountKey(candidate.DestinationAccountName) is null)
                Invalidate(candidate, [$"Account '{candidate.DestinationAccountName}' does not exist and is not included in the Accounts worksheet."]);
            if (!candidate.IsValid) continue;

            switch (candidate.Payload)
            {
                case ExpenseImport data when AccountKey(data.Account)?.StartsWith("id:", StringComparison.Ordinal) == true:
                {
                    var core = TransactionCoreKey("Expense", data.Date, data.Amount, AccountKey(data.Account)!);
                    var exact = expenseFullKeys.Contains($"{core}|{Normalize(data.Category)}|{Normalize(data.SubCategory)}|{Normalize(data.Merchant)}|{Normalize(data.Description)}");
                    var possible = expenseCoreKeys.Contains(core);
                    MarkDuplicate(candidate, exact ? ImportDuplicateStatus.Exact : possible ? ImportDuplicateStatus.Possible : ImportDuplicateStatus.None, exact ? "An identical expense exists." : possible ? "A transaction with the same date, amount and account exists; review before importing." : null);
                    break;
                }
                case IncomeImport data when AccountKey(data.Account)?.StartsWith("id:", StringComparison.Ordinal) == true:
                {
                    var core = TransactionCoreKey("Income", data.Date, data.Amount, AccountKey(data.Account)!);
                    var exact = incomeFullKeys.Contains($"{core}|{Normalize(data.Source)}|{Normalize(data.Description)}");
                    var possible = incomeCoreKeys.Contains(core);
                    MarkDuplicate(candidate, exact ? ImportDuplicateStatus.Exact : possible ? ImportDuplicateStatus.Possible : ImportDuplicateStatus.None, exact ? "An identical income entry exists." : possible ? "An entry with the same date, amount and account exists; review before importing." : null);
                    break;
                }
                case TransferImport data when AccountKey(data.FromAccount)?.StartsWith("id:", StringComparison.Ordinal) == true && AccountKey(data.ToAccount)?.StartsWith("id:", StringComparison.Ordinal) == true:
                {
                    var core = $"Transfer|{data.Date:yyyyMMdd}|{MoneyKey(data.Amount)}|{AccountKey(data.FromAccount)}|{AccountKey(data.ToAccount)}";
                    var exact = transferFullKeys.Contains($"{core}|{Normalize(data.Description)}");
                    var possible = transferCoreKeys.Contains(core);
                    MarkDuplicate(candidate, exact ? ImportDuplicateStatus.Exact : possible ? ImportDuplicateStatus.Possible : ImportDuplicateStatus.None, exact ? "An identical transfer exists." : possible ? "A transfer with the same date, amount and accounts exists; review before importing." : null);
                    break;
                }
                case BudgetImport data when data.Year.HasValue && data.Month.HasValue:
                {
                    var old = budgets.FirstOrDefault(item => item.Year == data.Year && item.Month == data.Month && item.Category == data.Category);
                    if (old is not null) MarkDuplicate(candidate, old.PlannedAmount == data.PlannedAmount ? ImportDuplicateStatus.Exact : ImportDuplicateStatus.Conflict, "A budget already exists for this category and month; it will not be overwritten.");
                    break;
                }
                case AssetImport data:
                    if (existingAssets.FirstOrDefault(item => Normalize(item.Name) == Normalize(data.Name)) is { } asset)
                        MarkDuplicate(candidate, asset.Type == data.Type && asset.CurrentValue == data.CurrentValue && asset.Institution == data.Institution && asset.Notes == data.Notes ? ImportDuplicateStatus.Exact : ImportDuplicateStatus.Conflict, "An asset with this name already exists; it will not be overwritten.");
                    break;
                case InvestmentImport data:
                    if (existingInvestments.FirstOrDefault(item => Normalize(item.Name) == Normalize(data.Name)) is { } investment)
                        MarkDuplicate(candidate, investment.CurrentValue == data.CurrentValue && investment.Institution == data.Institution && investment.Notes == data.Notes ? ImportDuplicateStatus.Exact : ImportDuplicateStatus.Conflict, "An investment with this name already exists; it will not be overwritten.");
                    break;
                case LiabilityImport data:
                    if (existingLiabilities.FirstOrDefault(item => Normalize(item.Name) == Normalize(data.Name)) is { } liability)
                        MarkDuplicate(candidate, liability.Type == data.Type && liability.CurrentBalance == data.CurrentBalance && liability.Institution == data.Institution && liability.Notes == data.Notes ? ImportDuplicateStatus.Exact : ImportDuplicateStatus.Conflict, "A liability with this name already exists; it will not be overwritten.");
                    break;
                case SavingsPlanImport data when data.StartDate.HasValue:
                    if (existingPlans.Any(item => item.Name == data.Name && item.PlannedAmount == data.PlannedAmount && item.DayOfMonth == data.DayOfMonth && item.StartDate == data.StartDate)) MarkDuplicate(candidate, ImportDuplicateStatus.Exact, "An identical savings plan exists.");
                    break;
            }
        }

        var uniqueEntities = preview.Candidates.Where(item => item.IsValid)
            .Select(item => (Candidate: item, Key: NonTransactionUniqueKey(item)))
            .Where(item => item.Key is not null)
            .GroupBy(item => item.Key!, StringComparer.OrdinalIgnoreCase);
        foreach (var group in uniqueEntities)
        {
            var rows = group.Select(item => item.Candidate).ToList();
            if (rows.Count < 2) continue;
            var first = rows[0].Payload;
            foreach (var duplicate in rows.Skip(1))
            {
                var exact = Equals(duplicate.Payload, first);
                MarkDuplicate(duplicate, exact ? ImportDuplicateStatus.Exact : ImportDuplicateStatus.Conflict,
                    exact ? "The same record appears more than once in this workbook." : "This record name or period appears more than once with different values.");
            }
        }

        var seenFull = new HashSet<string>(StringComparer.Ordinal);
        var seenCore = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in preview.Candidates.Where(item => item.IsValid).OrderBy(item => item.Id))
        {
            var (full, core) = TransactionKeys(candidate);
            if (full is null || core is null) continue;
            if (!seenFull.Add(full))
            {
                MarkDuplicate(candidate, ImportDuplicateStatus.Exact, "An identical transaction row appears earlier in this workbook.");
                continue;
            }
            if (!seenCore.Add(core) && candidate.DuplicateStatus == ImportDuplicateStatus.None)
                MarkDuplicate(candidate, ImportDuplicateStatus.Possible, "A transaction with the same date, amount and account appears earlier in this workbook; review before importing.");
        }
    }

    private static (string? Full, string? Core) TransactionKeys(ExcelImportCandidate candidate)
    {
        switch (candidate.Payload)
        {
            case ExpenseImport item:
            {
                var core = $"E|{item.Date:yyyyMMdd}|{item.Amount}|{Normalize(item.Account)}";
                return ($"{core}|{Normalize(item.Category)}|{Normalize(item.SubCategory)}|{Normalize(item.Merchant)}|{Normalize(item.Description)}", core);
            }
            case IncomeImport item:
            {
                var core = $"I|{item.Date:yyyyMMdd}|{item.Amount}|{Normalize(item.Account)}";
                return ($"{core}|{Normalize(item.Source)}|{Normalize(item.Description)}", core);
            }
            case TransferImport item:
            {
                var core = $"T|{item.Date:yyyyMMdd}|{item.Amount}|{Normalize(item.FromAccount)}|{Normalize(item.ToAccount)}";
                return ($"{core}|{Normalize(item.Description)}", core);
            }
            default: return (null, null);
        }
    }

    private static string? NonTransactionUniqueKey(ExcelImportCandidate candidate) => candidate.Payload switch
    {
        AssetImport item => "Asset|" + Normalize(item.Name),
        InvestmentImport item => "Investment|" + Normalize(item.Name),
        LiabilityImport item => "Liability|" + Normalize(item.Name),
        BudgetImport item => item.Year.HasValue && item.Month.HasValue
            ? $"Budget|{item.Year}|{item.Month}|{Normalize(item.Category)}"
            : $"Budget|{candidate.Worksheet}|{Normalize(item.Category)}",
        SavingsPlanImport item => $"Plan|{Normalize(item.Name)}|{item.StartDate:yyyyMMdd}",
        _ => null
    };

    private static void ValidatePackage(byte[] content)
    {
        if (content.Length < 4 || content[0] != (byte)'P' || content[1] != (byte)'K')
            throw new ExcelImportException("The uploaded file is not an .xlsx workbook.");
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            if (archive.Entries.Count > 1000 || archive.Entries.Sum(entry => entry.Length) > 25 * 1024 * 1024)
                throw new ExcelImportException("The expanded workbook is too large to process safely.");
            if (archive.Entries.Any(entry => entry.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase)
                                             || entry.FullName.StartsWith("xl/activeX/", StringComparison.OrdinalIgnoreCase)
                                             || entry.FullName.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase)))
                throw new ExcelImportException("Macro-enabled, ActiveX, or externally linked workbooks are not supported.");
            if (!archive.Entries.Any(entry => entry.FullName.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase))
                || !archive.Entries.Any(entry => entry.FullName.Equals("xl/workbook.xml", StringComparison.OrdinalIgnoreCase)))
                throw new ExcelImportException("The file contents do not match an Excel .xlsx workbook.");
        }
        catch (InvalidDataException) { throw new ExcelImportException("The uploaded file is not a valid .xlsx package."); }
    }

    private static IEnumerable<string> PayloadLengthErrors(object? payload)
    {
        IEnumerable<(string Name, string? Value, int Maximum)> fields = payload switch
        {
            ExpenseImport item => [("Category", item.Category, 100), ("SubCategory", item.SubCategory, 100), ("Merchant", item.Merchant, 200), ("Description", item.Description, 1000)],
            IncomeImport item => [("Source", item.Source, 150), ("Description", item.Description, 1000)],
            TransferImport item => [("Description", item.Description, 1000)],
            AccountImport item => [("Name", item.Name, 100), ("Type", item.Type, 40), ("Institution", item.Institution, 100), ("Notes", item.Notes, 1000)],
            BudgetImport item => [("Category", item.Category, 100)],
            AssetImport item => [("Name", item.Name, 150), ("Type", item.Type, 50), ("Institution", item.Institution, 100), ("Notes", item.Notes, 1000)],
            InvestmentImport item => [("Name", item.Name, 150), ("Institution", item.Institution, 100), ("Notes", item.Notes, 1000)],
            LiabilityImport item => [("Name", item.Name, 150), ("Type", item.Type, 50), ("Institution", item.Institution, 100), ("Notes", item.Notes, 1000)],
            SavingsPlanImport item => [("Name", item.Name, 150), ("PlanType", item.PlanType, 40), ("Investment", item.Investment, 150), ("Institution", item.Institution, 100), ("Notes", item.Notes, 1000)],
            _ => []
        };
        return fields.Where(field => field.Value?.Length > field.Maximum)
            .Select(field => $"{field.Name} exceeds {field.Maximum} characters.");
    }

    private static string ReadText(IXLCell cell, List<string> errors, string field)
    {
        if (cell.IsEmpty()) return string.Empty;
        if (cell.HasFormula) { errors.Add($"{field} must be text or a value, not a formula."); return string.Empty; }
        return cell.GetString().Trim();
    }

    private static DateTime? ParseDateText(string value, string field, List<string> errors)
    {
        foreach (var format in new[] { "yyyy-MM-dd", "dd/MM/yyyy" })
            if (DateTime.TryParseExact(value, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date.Date;
        errors.Add($"{field} must be an Excel date, yyyy-MM-dd, or dd/MM/yyyy.");
        return null;
    }

    private static int? ParseInt(string value, string field, List<string> errors, int minimum, int maximum)
    {
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) || number < minimum || number > maximum)
        {
            errors.Add($"{field} must be between {minimum} and {maximum}.");
            return null;
        }
        return number;
    }

    private static int? ParseOptionalInt(string value, string field, List<string> errors, int minimum, int maximum) =>
        string.IsNullOrWhiteSpace(value) ? null : ParseInt(value, field, errors, minimum, maximum);

    private static string CleanOriginalName(string name)
    {
        var cleaned = Regex.Replace(name, @"\s+\d{6,}\s*$", string.Empty, RegexOptions.CultureInvariant).Trim();
        return Regex.Replace(cleaned, @"\s+", " ", RegexOptions.CultureInvariant);
    }

    private static bool LooksLikeHolding(string name) =>
        !name.Equals("Public Mutual Unit Trust", StringComparison.OrdinalIgnoreCase)
        && Regex.IsMatch(name, @"\b(UOB|HLB|PBB|Allianz|Public|EPF|Manulife|CGS|Axia|Gold)\b|金", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string? InstitutionFromName(string name)
    {
        foreach (var institution in new[] { "UOB", "HLB", "PBB", "Public Mutual", "Manulife", "Allianz", "EPF", "CGS" })
            if (name.StartsWith(institution, StringComparison.OrdinalIgnoreCase)) return institution;
        return null;
    }

    private static string? EmptyToNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();
    private static string MoneyKey(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    private static string TransactionCoreKey(string type, DateTime date, decimal amount, string accountKey) =>
        $"{type}|{date:yyyyMMdd}|{MoneyKey(amount)}|{accountKey}";
    private static string CacheKey(string id) => "excel-import-preview:" + id;

    private static ExcelImportCandidate NewCandidate(ExcelImportPreview preview, string sheet, int row, string type, string summary, object? payload, string? account = null, string? destination = null)
    {
        var candidate = new ExcelImportCandidate { Id = preview.Candidates.Count + 1, Worksheet = sheet, RowNumber = row, RecordType = type, Summary = summary, Payload = payload, AccountName = account, DestinationAccountName = destination };
        preview.Candidates.Add(candidate);
        return candidate;
    }

    private static void Invalidate(ExcelImportCandidate candidate, IEnumerable<string> errors)
    {
        candidate.IsValid = false;
        candidate.Errors.AddRange(errors.Distinct());
    }

    private static void MarkDuplicate(ExcelImportCandidate candidate, ImportDuplicateStatus status, string? message)
    {
        if (status == ImportDuplicateStatus.None || candidate.DuplicateStatus == ImportDuplicateStatus.Exact) return;
        candidate.DuplicateStatus = status;
        candidate.DuplicateMessage = message;
    }

    private static Account ResolveAccount(IReadOnlyDictionary<string, Account> accounts, string name, IReadOnlySet<string> selectedNames)
    {
        if (!accounts.TryGetValue(Normalize(name), out var account)) throw new ExcelImportException($"Account '{name}' is not available for the selected rows.");
        if (!account.IsActive) throw new ExcelImportException("Cannot post to an archived account.");
        if (account.Id == 0 && !selectedNames.Contains(Normalize(name))) throw new ExcelImportException($"Select the new account '{name}' before importing its transactions.");
        return account;
    }

    public sealed record ExpenseImport(DateTime Date, decimal Amount, string Account, string Category, string? SubCategory, string? Merchant, string? Description);
    public sealed record IncomeImport(DateTime Date, decimal Amount, string Account, string Source, string? Description);
    public sealed record TransferImport(DateTime Date, decimal Amount, string FromAccount, string ToAccount, string? Description);
    public sealed record AccountImport(string Name, string Type, string? Institution, decimal StartingBalance, decimal BalanceAdjustment, string? Notes);
    public sealed record BudgetImport(int? Year, int? Month, string Category, decimal PlannedAmount);
    public sealed record AssetImport(string Name, string Type, decimal CurrentValue, string? Institution, string? Notes);
    public sealed record InvestmentImport(string Name, string? Institution, decimal CurrentValue, string? Notes);
    public sealed record LiabilityImport(string Name, string Type, decimal CurrentBalance, string? Institution, string? Notes);
    public sealed record SavingsPlanImport(string Name, string PlanType, decimal PlannedAmount, int? DayOfMonth, DateTime? StartDate, DateTime? EndDate, string? Investment, string? Institution, string? Notes);

    private static bool IsConstraintViolation(DbUpdateException exception)
    {
        return exception.InnerException switch
        {
            SqliteException { SqliteErrorCode: 19 } => true,
            SqlException { Number: 2601 or 2627 } => true,
            _ => false
        };
    }
}
