using Iris_project.Models;
using Microsoft.EntityFrameworkCore;

namespace Iris_project.Data;

public class FinanceDbContext(DbContextOptions<FinanceDbContext> options) : DbContext(options)
{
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

        modelBuilder.Entity<Expense>()
            .HasOne(expense => expense.Account)
            .WithMany(account => account.Expenses)
            .HasForeignKey(expense => expense.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Income>()
            .HasOne(income => income.Account)
            .WithMany(account => account.IncomeEntries)
            .HasForeignKey(income => income.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Transfer>()
            .HasOne(transfer => transfer.FromAccount)
            .WithMany(account => account.TransfersFrom)
            .HasForeignKey(transfer => transfer.FromAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Transfer>()
            .HasOne(transfer => transfer.ToAccount)
            .WithMany(account => account.TransfersTo)
            .HasForeignKey(transfer => transfer.ToAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Transfer>().ToTable(table =>
        {
            table.HasCheckConstraint("CK_Transfers_DifferentAccounts", "FromAccountId <> ToAccountId");
            table.HasCheckConstraint("CK_Transfers_PositiveAmount", "Amount > 0");
        });

        modelBuilder.Entity<Account>()
            .HasIndex(account => account.Name)
            .IsUnique();

        modelBuilder.Entity<Budget>()
            .HasIndex(budget => new { budget.Year, budget.Month, budget.Category })
            .IsUnique();

        modelBuilder.Entity<SavingsPlan>()
            .HasOne(plan => plan.Investment)
            .WithMany()
            .HasForeignKey(plan => plan.InvestmentId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<RecurringTransaction>()
            .HasOne(schedule => schedule.Account)
            .WithMany()
            .HasForeignKey(schedule => schedule.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<RecurringTransaction>()
            .HasOne(schedule => schedule.DestinationAccount)
            .WithMany()
            .HasForeignKey(schedule => schedule.DestinationAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<RecurringTransactionOccurrence>()
            .HasOne(occurrence => occurrence.RecurringTransaction)
            .WithMany(schedule => schedule.Occurrences)
            .HasForeignKey(occurrence => occurrence.RecurringTransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<RecurringTransactionOccurrence>()
            .HasIndex(occurrence => new { occurrence.RecurringTransactionId, occurrence.OccurrenceDate })
            .IsUnique();

        modelBuilder.Entity<ExcelImportBatch>()
            .HasIndex(batch => batch.Fingerprint)
            .IsUnique();
    }
}
