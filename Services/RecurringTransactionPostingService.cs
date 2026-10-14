using Iris_project.Data;
using Iris_project.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace Iris_project.Services;

public class RecurringTransactionPostingService(FinanceDbContext db, ILogger<RecurringTransactionPostingService> logger)
{
    public async Task<int> PostDueOccurrencesAsync(DateTime? throughDate = null, CancellationToken cancellationToken = default)
    {
        var today = (throughDate ?? DateTime.Today).Date;
        var schedules = await db.RecurringTransactions.AsNoTracking()
            .Include(schedule => schedule.Account)
            .Include(schedule => schedule.DestinationAccount)
            .Where(schedule => schedule.IsActive && schedule.StartDate <= today && (!schedule.EndDate.HasValue || schedule.EndDate.Value >= schedule.StartDate))
            .OrderBy(schedule => schedule.Id)
            .ToListAsync(cancellationToken);

        var postedCount = 0;
        foreach (var schedule in schedules)
        {
            if (schedule.Frequency != "Monthly" || schedule.ScheduledDay is < 1 or > 31)
                continue;
            if (schedule.Account is not { IsActive: true })
            {
                logger.LogInformation("Skipping recurring schedule {ScheduleId}: source account is inactive.", schedule.Id);
                continue;
            }
            if (schedule.Type == "Transfer" && schedule.DestinationAccount is not { IsActive: true })
            {
                logger.LogInformation("Skipping recurring schedule {ScheduleId}: destination account is inactive.", schedule.Id);
                continue;
            }

            var lastOccurrence = await db.RecurringTransactionOccurrences.AsNoTracking()
                .Where(occurrence => occurrence.RecurringTransactionId == schedule.Id)
                .OrderByDescending(occurrence => occurrence.OccurrenceDate)
                .Select(occurrence => (DateTime?)occurrence.OccurrenceDate)
                .FirstOrDefaultAsync(cancellationToken);

            foreach (var occurrenceDate in MonthlyScheduleCalculator.DueOccurrences(
                         schedule.StartDate, schedule.ScheduledDay, schedule.EndDate, lastOccurrence, today))
            {
                if (schedule.Type == "Transfer" && schedule.DestinationAccountId == schedule.AccountId)
                {
                    logger.LogWarning("Skipping recurring schedule {ScheduleId}: source and destination accounts are the same.", schedule.Id);
                    break;
                }

                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                var alreadyPosted = await db.RecurringTransactionOccurrences.AnyAsync(
                    item => item.RecurringTransactionId == schedule.Id && item.OccurrenceDate == occurrenceDate,
                    cancellationToken);
                if (alreadyPosted)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    lastOccurrence = occurrenceDate;
                    continue;
                }

                if (schedule.Type == "Expense")
                {
                    db.Expenses.Add(new Expense
                    {
                        Date = occurrenceDate,
                        Amount = schedule.Amount,
                        Type = "Expense",
                        Category = string.IsNullOrWhiteSpace(schedule.Category) ? "Other" : schedule.Category,
                        Merchant = schedule.Name,
                        AccountId = schedule.AccountId,
                        Description = schedule.Description
                    });
                }
                else if (schedule.Type == "Transfer" && schedule.DestinationAccountId.HasValue)
                {
                    db.Transfers.Add(new Transfer
                    {
                        Date = occurrenceDate,
                        Amount = schedule.Amount,
                        FromAccountId = schedule.AccountId,
                        ToAccountId = schedule.DestinationAccountId.Value,
                        Description = schedule.Description ?? schedule.Name
                    });
                }
                else
                {
                    await transaction.RollbackAsync(cancellationToken);
                    logger.LogWarning("Skipping recurring schedule {ScheduleId}: its type or destination is invalid.", schedule.Id);
                    break;
                }

                db.RecurringTransactionOccurrences.Add(new RecurringTransactionOccurrence
                {
                    RecurringTransactionId = schedule.Id,
                    OccurrenceDate = occurrenceDate,
                    PostedAt = DateTime.UtcNow
                });

                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    postedCount++;
                    lastOccurrence = occurrenceDate;
                }
                catch (DbUpdateException exception) when (IsConstraintViolation(exception))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    db.ChangeTracker.Clear();
                    var winnerPosted = await db.RecurringTransactionOccurrences.AsNoTracking().AnyAsync(
                        item => item.RecurringTransactionId == schedule.Id && item.OccurrenceDate == occurrenceDate,
                        cancellationToken);
                    if (!winnerPosted) throw;
                    lastOccurrence = occurrenceDate;
                }
            }
        }

        return postedCount;
    }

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
