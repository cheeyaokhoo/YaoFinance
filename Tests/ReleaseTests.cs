using System.Net;
using System.Text.RegularExpressions;
using Iris_project.Data;
using Iris_project.Models;
using Iris_project.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public class ReleaseTests : IDisposable
{
    readonly WebApplicationFactory<Program> host;
    readonly IServiceScope scope;
    readonly HttpClient client;
    readonly string password = Guid.NewGuid() + "!Aa1";
    T Get<T>() where T : notnull => scope.ServiceProvider.GetRequiredService<T>();
    FinanceDbContext Db => Get<FinanceDbContext>();
    UserManager<IdentityUser> Users => Get<UserManager<IdentityUser>>();

    public ReleaseTests()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        host = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:FinanceDatabase", $"Data Source={path};Pooling=False");
            b.ConfigureServices(services => services.Remove(services.Single(x =>
                x.ImplementationType == typeof(RecurringTransactionPostingWorker))));
        });
        client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        scope = host.Services.CreateScope();
        Assert.Equal(path, Db.Database.GetDbConnection().DataSource);
        Assert.Equal(path, Get<OwnerContext>().Database.GetDbConnection().DataSource);
        Db.Database.Migrate();
        Get<OwnerContext>().Database.Migrate();
    }

    public void Dispose()
    {
        var path = Db.Database.GetDbConnection().DataSource;
        scope.Dispose();
        client.Dispose();
        host.Dispose();
        File.Delete(path);
    }

    async Task<HttpResponseMessage> Post(string page, Dictionary<string,string> data)
    {
        var html = await client.GetStringAsync(page.Split('?')[0]);
        data["__RequestVerificationToken"] = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        return await client.PostAsync(page, new FormUrlEncodedContent(data));
    }

    async Task Login()
    {
        Assert.True(await OwnerCommand.ExecuteAsync(Users, "init", password));
        var response = await Post("/Login", new() { ["password"] = password, ["RememberMe"] = "true" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), h => h.Contains("__Host-YaoOwner") && h.Contains("expires=") && h.Contains("secure"));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Excel?handler=ExportAccounts")]
    [InlineData("/Excel?handler=Template")]
    [InlineData("/Accounts")]
    [InlineData("/Transactions")]
    [InlineData("/NetWorth")]
    [InlineData("/Receipts/private.jpg")]
    [InlineData("/uploads/sample.jpg")]
    public async Task Anonymous(string url) =>
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync(url)).StatusCode);

    [Fact]
    public async Task NoAnonymousWrite() =>
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync("/RecurringTransactions?handler=ProcessDue", null)).StatusCode);

    [Fact]
    public async Task LoginRequiresToken() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/Login", null)).StatusCode);

    [Fact]
    public async Task SingleOwner()
    {
        await Login();
        Assert.False(await OwnerCommand.ExecuteAsync(Users, "init", password));
        Get<OwnerContext>().Users.Add(new IdentityUser("another"));
        await Assert.ThrowsAsync<DbUpdateException>(() => Get<OwnerContext>().SaveChangesAsync());
    }

    [Fact]
    public async Task Lockout()
    {
        Assert.True(await OwnerCommand.ExecuteAsync(Users, "init", password));
        for (int i=0; i<5; i++) await Post("/Login", new() { ["password"] = Guid.NewGuid().ToString() });
        Get<OwnerContext>().ChangeTracker.Clear();
        Assert.True(await Users.IsLockedOutAsync((await Users.FindByIdAsync("owner"))!));
    }

    [Fact]
    public async Task ResetRevokes()
    {
        await Login();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
        Assert.True(await OwnerCommand.ExecuteAsync(Users, "reset-password", password + "x"));
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword()
    {
        await Login();
        var result = await Post("/ChangePassword", new() { ["current"]=password, ["password"]=password+"x", ["confirm"]=password+"x" });
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Post("/Login", new() { ["password"]=password+"x" })).StatusCode);
    }

    [Fact]
    public async Task TransfersAndArchive()
    {
        var a = new Account { Name="A", StartingBalance=100, BalanceAdjustment=5 };
        var b = new Account { Name="B", StartingBalance=50, IsActive=false };
        Db.Add(new Transfer { FromAccount=a, ToAccount=b, Amount=30 });
        Db.Add(new Expense { Account=a, Amount=10, Category="Food" });
        Db.Add(new Income { Account=a, Amount=20, Source="Test" });
        await Db.SaveChangesAsync();
        var balances = await Get<AccountBalanceService>().GetBalancesAsync();
        Assert.Equal(85, balances[0].CurrentBalance);
        Assert.Equal(165, balances.Sum(x=>x.CurrentBalance));
        Assert.Equal(165, (await Get<NetWorthService>().GetSummaryAsync()).NetWorth);
    }

    [Fact]
    public async Task ScheduleBlocksDelete()
    {
        await Login();
        var a = new Account { Name="A" };
        Db.Add(new RecurringTransaction { Account=a, Name="Monthly", Amount=2 });
        await Db.SaveChangesAsync();
        await Post("/Accounts/Delete/"+a.Id, new());
        Assert.True(await Db.Accounts.AnyAsync());
    }

    [Theory]
    [InlineData("1.001",true)]
    [InlineData("1.00",false)]
    [InlineData("0.01",true)]
    public async Task ExpenseValidation(string amount, bool active)
    {
        await Login();
        var a = new Account { Name="A", IsActive=active };
        Db.Add(a);
        await Db.SaveChangesAsync();
        await Post("/Expenses/Create", new() { ["Expense.Amount"]=amount, ["Expense.Category"]="Test", ["Expense.AccountId"]=a.Id.ToString() });
        Assert.Equal(active && amount=="0.01", await Db.Expenses.AnyAsync());
    }

    [Fact]
    public async Task EditAndSharedReceipt()
    {
        await Login();
        var store = Get<ReceiptImageStore>();
        Assert.Null(store.Find("/Receipts/../test.jpg"));
        var image = new byte[12];
        image[0]=255; image[1]=216; image[2]=255;
        var path = await store.SaveAsync(image, ".jpg");
        try
        {
            var a = new Account { Name="A" };
            var expense = new Expense { Account=a, Amount=1, Category="Food", ReceiptImagePath=path };
            Db.Add(expense);
            Db.Add(new Expense { Account=a, Amount=2, Category="Food", ReceiptImagePath=path });
            await Db.SaveChangesAsync();
            await Post("/Expenses/Edit/"+expense.Id, new() { ["Expense.Id"]=expense.Id.ToString(), ["Expense.Amount"]="3", ["Expense.AccountId"]=a.Id.ToString(), ["Expense.Category"]="Food", ["Expense.Type"]="Other" });
            Assert.Equal(-5, (await Get<AccountBalanceService>().GetBalancesAsync()).Single().CurrentBalance);
            await Post("/Expenses/Delete/"+expense.Id, new());
            Assert.Single(await Db.Expenses.ToListAsync());
            Assert.Equal(image, await client.GetByteArrayAsync(path));
        }
        finally { File.Delete(store.Find(path)!); }
    }
    [Fact]
    public async Task LogoutRequiresPostAndToken()
    {
        await Login();
        const string url = "/ChangePassword?handler=Logout";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Excel")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(url, new())).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Excel")).StatusCode);
    }

    [Fact]
    public async Task ImportRechecksArchiveAtConfirmation()
    {
        var account = new Account { Name="Test" };
        Db.Add(account);
        await Db.SaveChangesAsync();
        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var sheet = workbook.AddWorksheet("Income");
        string[] headers = ["Date","Source","Amount","Account"];
        for (var i=0; i<headers.Length; i++) sheet.Cell(1,i+1).Value=headers[i];
        sheet.Cell(2,1).Value=DateTime.Today;
        sheet.Cell(2,2).Value="Test";
        sheet.Cell(2,3).Value=5;
        sheet.Cell(2,4).Value=account.Name;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var imports = Get<ExcelImportService>();
        var preview = await imports.CreatePreviewAsync(stream.ToArray(), "test.xlsx");
        var row = Assert.Single(preview.Candidates);
        Assert.True(row.CanImport);
        account.IsActive=false;
        await Db.SaveChangesAsync();
        await Assert.ThrowsAsync<ExcelImportException>(() => imports.ConfirmAsync(preview.Id, [row.Id], null, null, null));
        Assert.False(await Db.IncomeEntries.AnyAsync());
        var retry = await imports.CreatePreviewAsync(stream.ToArray(), "test.xlsx");
        Assert.False(Assert.Single(retry.Candidates).CanImport);
    }

    [Fact]
    public async Task RecurringPostingWithoutSessionIsIdempotent()
    {
        Db.Add(new RecurringTransaction { Account=new Account { Name="Test" }, Name="Test", Amount=1 });
        await Db.SaveChangesAsync();
        var posting = Get<RecurringTransactionPostingService>();
        Assert.Equal(1, await posting.PostDueOccurrencesAsync());
        Assert.Equal(0, await posting.PostDueOccurrencesAsync());
        Assert.Single(await Db.Expenses.ToListAsync());
    }

    private async Task<string?> Prompt(string input, bool paste = false)
    {
        using var output = new StringWriter();
        var keys = new Queue<ConsoleKeyInfo>(input.Select(c => new ConsoleKeyInfo(c,
            paste ? (ConsoleKey)0 : c switch
            {
                '\r' => ConsoleKey.Enter,
                '\b' => ConsoleKey.Backspace,
                _ => ConsoleKey.A
            }, false, false, false)));
        var error = await OwnerCommand.PromptAsync(Users, "init", keys.Dequeue, output);
        var leaked = (output.ToString() + error).Contains(password);
        Assert.False(leaked);
        return error;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnerInputPreservesExactPassword(bool paste)
    {
        var secret = " " + password + " !@#$%^&*()[]{}+~=中文 ";
        var input = paste ? secret : "x\b" + secret;
        Assert.Null(await Prompt(input + "\r" + secret + "\r", paste));
        var owner = await Users.FindByIdAsync("owner");
        Assert.NotNull(owner);
        Assert.True(await Users.CheckPasswordAsync(owner, secret));
        Assert.False(await Users.CheckPasswordAsync(owner, secret.Trim()));
        Assert.Contains("already exists", await Prompt(""));
    }

    [Fact]
    public async Task OwnerInputMismatch()
    {
        Assert.Contains("does not match", await Prompt(password + "\r" + password + "x\r"));
        Assert.False(await Users.Users.AnyAsync());
    }

    [Fact]
    public async Task OwnerInputRawPasteShortcut()
    {
        Assert.Contains("terminal Paste", await Prompt("\u0016\r"));
        Assert.Contains("No password", await Prompt("\r"));
        Assert.False(await Users.Users.AnyAsync());
    }

    [Fact]
    public async Task OwnerInputLengthBoundary()
    {
        var secret = password[..8] + password[^4..];
        Assert.False(await OwnerCommand.ExecuteAsync(Users, "init", secret[1..]));
        Assert.True(await OwnerCommand.ExecuteAsync(Users, "init", secret));
    }

    [Fact]
    public async Task OwnerInputPolicy()
    {
        var policy = Users.Options.Password;
        Assert.Equal(12, policy.RequiredLength);
        Assert.Equal(1, policy.RequiredUniqueChars);
        Assert.True(policy.RequireUppercase && policy.RequireLowercase && policy.RequireDigit && policy.RequireNonAlphanumeric);
        var weak = Guid.NewGuid().ToString("N")[..5].ToLowerInvariant();
        var error = await Prompt(weak + "\r" + weak + "\r");
        Assert.Contains("12 characters", error);
        Assert.Contains("uppercase", error);
        Assert.Contains("non-alphanumeric", error);
        Assert.False(await Users.Users.AnyAsync());
    }

    [Fact]
    public async Task OwnerInputMissingSchema()
    {
        var db = Get<OwnerContext>();
        db.Database.SetConnectionString("Data Source=:memory:");
        Assert.Contains("Database operation failed", await Prompt(""));
    }
}
