using Iris_project.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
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

builder.Logging.AddFilter(
    "Microsoft.AspNetCore.Diagnostics", LogLevel.Error);
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.None);
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None);

if (builder.Environment.IsProduction())
{
    builder.Services.AddDbContext<SqlOwnerContext>(o => OwnerContext.Configure(o, true, financeConnectionString));
    builder.Services.AddScoped<OwnerContext>(sp => sp.GetRequiredService<SqlOwnerContext>());
}
else builder.Services.AddDbContext<OwnerContext>(o => OwnerContext.Configure(o, false, financeConnectionString));

builder.Services.AddIdentityCore<IdentityUser>(o =>
{
    o.Password.RequiredLength = 12;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddEntityFrameworkStores<OwnerContext>().AddSignInManager().AddDefaultTokenProviders();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Events.OnValidatePrincipal = async context =>
    {
        var manager = context.HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>();
        if ((await manager.ValidateSecurityStampAsync(context.Principal))?.Id != "owner")
            context.RejectPrincipal();
    };
    o.LoginPath = "/Login";
    o.Cookie.Name = "__Host-YaoOwner";
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = false;
});
builder.Services.AddAuthorization(o => o.FallbackPolicy = o.DefaultPolicy);
var app = builder.Build();
if (args.FirstOrDefault() == "owner")
{
    Environment.ExitCode = await Iris_project.Services.OwnerCommand.RunAsync(app, args);
    return;
}
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var exception = context.Features
        .Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()
        ?.Error;

    var logger = context.RequestServices
        .GetRequiredService<ILogger<Program>>();

    logger.LogError(exception,
        "Request failed {Trace}", context.TraceIdentifier);

    context.Response.StatusCode = 500;

    await context.Response.WriteAsync("Request failed.");
}));
app.UseHttpsRedirection();
app.UseWhen(c => c.Request.Path.StartsWithSegments("/css") || c.Request.Path.StartsWithSegments("/js"),
    branch => branch.UseStaticFiles());
app.UseRouting();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    await next();
});
app.UseAuthorization();
if (app.Environment.IsDevelopment()) app.MapOpenApi().RequireAuthorization();
app.MapRazorPages();
app.MapControllers();
app.Run();

public partial class Program { }
