using Iris_project.Models;

namespace Iris_project.Services;

public static class MonthlyScheduleCalculator
{
    public static DateTime OccurrenceInMonth(int year, int month, int scheduledDay)
    {
        var day = Math.Min(scheduledDay, DateTime.DaysInMonth(year, month));
        return new DateTime(year, month, day);
    }

    public static DateTime? NextOccurrenceAfter(
        DateTime startDate,
        int? scheduledDay,
        DateTime? endDate,
        DateTime afterDate,
        DateTime? lastOccurrence = null)
    {
        if (!scheduledDay.HasValue) return null;

        var boundary = afterDate.Date;
        if (lastOccurrence.HasValue && lastOccurrence.Value.Date > boundary)
            boundary = lastOccurrence.Value.Date;

        var month = new DateTime(Math.Max(startDate.Year, boundary.Year), 1, 1);
        if (startDate.Year > boundary.Year)
            month = new DateTime(startDate.Year, startDate.Month, 1);
        else if (startDate.Year < boundary.Year || startDate.Month < boundary.Month)
            month = new DateTime(boundary.Year, boundary.Month, 1);
        else
            month = new DateTime(startDate.Year, startDate.Month, 1);

        while (true)
        {
            var occurrence = OccurrenceInMonth(month.Year, month.Month, scheduledDay.Value);
            if (occurrence >= startDate.Date && occurrence > boundary && (!endDate.HasValue || occurrence <= endDate.Value.Date))
                return occurrence;
            if (endDate.HasValue && occurrence > endDate.Value.Date) return null;
            month = month.AddMonths(1);
        }
    }

    public static IEnumerable<DateTime> DueOccurrences(
        DateTime startDate,
        int scheduledDay,
        DateTime? endDate,
        DateTime? lastOccurrence,
        DateTime throughDate)
    {
        var month = new DateTime(startDate.Year, startDate.Month, 1);
        if (lastOccurrence.HasValue && lastOccurrence.Value.Date >= startDate.Date)
            month = new DateTime(lastOccurrence.Value.Year, lastOccurrence.Value.Month, 1).AddMonths(1);

        var lastMonth = new DateTime(throughDate.Year, throughDate.Month, 1);
        while (month <= lastMonth)
        {
            var occurrence = OccurrenceInMonth(month.Year, month.Month, scheduledDay);
            if (occurrence >= startDate.Date
                && occurrence <= throughDate.Date
                && (!endDate.HasValue || occurrence <= endDate.Value.Date)
                && (!lastOccurrence.HasValue || occurrence > lastOccurrence.Value.Date))
            {
                yield return occurrence;
            }

            month = month.AddMonths(1);
        }
    }

    public static DateTime? NextOccurrence(RecurringTransaction schedule, DateTime? lastOccurrence, DateTime today) =>
        NextOccurrenceAfter(schedule.StartDate, schedule.ScheduledDay, schedule.EndDate, today.AddDays(-1), lastOccurrence);

    public static DateTime? NextOccurrence(SavingsPlan plan, DateTime? lastOccurrence, DateTime today) =>
        NextOccurrenceAfter(plan.StartDate, plan.DayOfMonth, plan.EndDate, today.AddDays(-1), lastOccurrence);
}
