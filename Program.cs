using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddRazorPages();
builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddHttpClient();
builder.Services.AddDbContext<Iris_project.Data.FinanceDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("FinanceDatabase")));
builder.Services.AddScoped<Iris_project.Services.DashboardService>();
builder.Services.AddScoped<Iris_project.Services.AccountBalanceService>();
builder.Services.AddScoped<Iris_project.Services.TransactionQueryService>();
builder.Services.AddScoped<Iris_project.Services.RecurringTransactionPostingService>();
builder.Services.AddHostedService<Iris_project.Services.RecurringTransactionPostingWorker>();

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
