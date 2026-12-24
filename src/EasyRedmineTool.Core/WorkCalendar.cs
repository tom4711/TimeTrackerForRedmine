namespace EasyRedmineTool.Core;

/// <summary>Weeks start on Monday; Saturday and Sunday are not work days. For ISO week numbers use <see cref="System.Globalization.ISOWeek"/>.</summary>
public static class WorkCalendar
{
    public static DateTime MondayOf(DateTime date) => date.Date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    public static DateTime QuarterStartOf(DateTime date) => new(date.Year, ((date.Month - 1) / 3 * 3) + 1, 1);

    /// <summary>Both days count.</summary>
    public static int CountWorkDays(DateTime from, DateTime to)
    {
        var count = 0;
        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            if (day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday) count++;
        }

        return count;
    }
}
