namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.SeriesBooking;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Books the same time on several days, one after the other.</summary>
public sealed class SeriesBookingService(ITimeEntryService timeEntries)
{
    /// <param name="progress">Called on the caller's thread before and after every day.</param>
    /// <param name="stop">Ends the series before the next day. The day that is being sent still finishes.</param>
    public async Task<SeriesBookingResult> BookAsync(
        RedmineConnection connection,
        SeriesBookingRequest request,
        Action<SeriesBookingProgress> progress,
        CancellationToken stop)
    {
        var booked = new List<DateTime>();
        var failures = new List<SeriesDayProblem>();
        SeriesDayProblem? unknown = null;

        for (var index = 0; index < request.Dates.Count && unknown is null && !stop.IsCancellationRequested; index++)
        {
            var step = new SeriesBookingProgress(request.Dates[index], index + 1, request.Dates.Count, Result: null);
            progress(step);

            var result = await timeEntries.CreateTimeEntryAsync(connection, ToTimeEntry(request, step.Date), CancellationToken.None);

            switch (result.Outcome)
            {
                case TimeEntryOutcome.Succeeded:
                    booked.Add(step.Date);
                    break;
                case TimeEntryOutcome.Unknown:
                    // Going on could repeat the problem for every remaining day.
                    unknown = new SeriesDayProblem(step.Date, result.Localized);
                    break;
                default:
                    failures.Add(new SeriesDayProblem(step.Date, result.Localized));
                    break;
            }

            progress(step with { Result = result });
        }

        return new SeriesBookingResult(request.Dates.Count, booked, failures, unknown);
    }

    private static TimeEntryRequest ToTimeEntry(SeriesBookingRequest request, DateTime date) => new()
    {
        IssueId = request.Ticket.Id,
        Hours = request.Hours,
        SpentOn = RedmineDates.FormatSpentOn(date),
        ActivityId = request.ActivityId,
        Comments = request.Comments,
        CustomFields = [.. TimeEntryCustomFields.ToRequest(request.CustomFields)]
    };
}
