using Iris_project.Models;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Data;

public class FinanceDbContext : DbContext
{
    public FinanceDbContext(DbContextOptions<FinanceDbContext> options) : base(options)
    {
    }

    protected FinanceDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Income> IncomeEntries => Set<Income>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<Investment> Investments => Set<Investment>();
    public DbSet<Liability> Liabilities => Set<Liability>();
    public DbSet<SavingsPlan> SavingsPlans => Set<SavingsPlan>();
    public DbSet<Transfer> Transfers => Set<Transfer>();
    public DbSet<RecurringTransaction> RecurringTransactions => Set<RecurringTransaction>();
    public DbSet<RecurringTransactionOccurrence> RecurringTransactionOccurrences => Set<RecurringTransactionOccurrence>();
    public DbSet<ExcelImportBatch> ExcelImportBatches => Set<ExcelImportBatch>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        FinanceModelConfiguration.Configure(modelBuilder);
    }
}
