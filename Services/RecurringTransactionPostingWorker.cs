namespace Iris_project.Services;

public class RecurringTransactionPostingWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<RecurringTransactionPostingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await PostDueSchedulesAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await PostDueSchedulesAsync(stoppingToken);
    }

    private async Task PostDueSchedulesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var posting = scope.ServiceProvider.GetRequiredService<RecurringTransactionPostingService>();
            var count = await posting.PostDueOccurrencesAsync(cancellationToken: cancellationToken);
            if (count > 0) logger.LogInformation("Posted {Count} due recurring occurrence(s).", count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Recurring transaction posting failed.");
        }
    }
}
