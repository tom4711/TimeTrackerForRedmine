namespace EasyRedmineTool.Core.Models.SeriesBooking;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;

/// <param name="Unknown">The day whose request got no confirmation. The series ends there.</param>
public sealed record SeriesBookingResult(
    int Planned,
    IReadOnlyList<DateTime> Booked,
    IReadOnlyList<SeriesDayProblem> Failures,
    SeriesDayProblem? Unknown)
{
    public bool WasStopped => Unknown is null && Booked.Count + Failures.Count < Planned;
}

public sealed record SeriesDayProblem(DateTime Date, LocalizedMessage Reason);

/// <param name="Number">Counts from one.</param>
/// <param name="Result">Null while the day is being sent.</param>
public sealed record SeriesBookingProgress(DateTime Date, int Number, int Count, TimeEntryOperationResult? Result);
