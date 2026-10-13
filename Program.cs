using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddRazorPages();
builder.Services.AddMemoryCache();
builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
var databaseProvider = builder.Configuration["DatabaseProvider"];
var financeConnectionString = builder.Configuration.GetConnectionString("FinanceDatabase");
if (builder.Environment.IsProduction())
{
    if (!string.Equals(databaseProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Production requires DatabaseProvider=SqlServer. SQLite fallback is disabled.");
    if (string.IsNullOrWhiteSpace(financeConnectionString))
        throw new InvalidOperationException("Production requires the ConnectionStrings:FinanceDatabase connection string.");

    builder.Services.AddDbContext<Iris_project.Data.SqlServerFinanceDbContext>(options =>
        options.UseSqlServer(financeConnectionString));
    builder.Services.AddScoped<Iris_project.Data.FinanceDbContext>(serviceProvider =>
        serviceProvider.GetRequiredService<Iris_project.Data.SqlServerFinanceDbContext>());
}
else
{
    financeConnectionString ??= "Data Source=yaofinance.db";
    builder.Services.AddDbContext<Iris_project.Data.FinanceDbContext>(options =>
        options.UseSqlite(financeConnectionString));
}
builder.Services.AddScoped<Iris_project.Services.DashboardService>();
builder.Services.AddScoped<Iris_project.Services.AccountBalanceService>();
builder.Services.AddScoped<Iris_project.Services.TransactionQueryService>();
builder.Services.AddScoped<Iris_project.Services.BudgetCalculationService>();
builder.Services.AddScoped<Iris_project.Services.NetWorthService>();
builder.Services.AddScoped<Iris_project.Services.FinanceExcelExportService>();
builder.Services.AddScoped<Iris_project.Services.ExcelImportService>();
builder.Services.AddScoped<Iris_project.Services.RecurringTransactionPostingService>();
builder.Services.AddHostedService<Iris_project.Services.RecurringTransactionPostingWorker>();

// 收据识别：API Key 只从 User Secrets / 环境变量读取，不写入 appsettings.json。
var deepSeekSettings = builder.Configuration.GetSection("DeepSeekApiSettings");
builder.Services.AddHttpClient<Iris_project.Services.IReceiptAiService, Iris_project.Services.DeepSeekReceiptAiService>(client =>
{
    var baseUrl = deepSeekSettings["BaseUrl"];
    client.BaseAddress = new Uri(string.IsNullOrWhiteSpace(baseUrl) ? "https://api.deepseek.com" : baseUrl);
    client.Timeout = TimeSpan.FromSeconds(90);   // 显式设置，不吃 HttpClient 的 100 秒默认值
    var apiKey = deepSeekSettings["ApiKey"];
    if (!string.IsNullOrWhiteSpace(apiKey))
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
});
builder.Services.AddScoped<Iris_project.Services.ReceiptImageStore>();

var app = builder.Build();
app.UseStaticFiles();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();

app.Run();
