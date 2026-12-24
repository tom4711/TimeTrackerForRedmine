namespace EasyRedmineTool.Core.ViewModels;

using EasyRedmineTool.Core.Localization;

/// <summary>What the form of a time entry may tell the page around it.</summary>
public interface IBookingPage
{
    LocalizedMessage Status { get; }

    void SetStatus(LocalizedMessage message);

    void SetWarning(LocalizedMessage message);

    /// <summary>Shows what the server really has, and keeps the message that asks the user to check it.</summary>
    Task RefreshAfterUnknownOutcomeAsync();
}

/// <summary>What a row of the booking list needs in addition.</summary>
public interface IBookingRowHost : IBookingPage
{
    bool IsClosed { get; }

    /// <summary>Limits how many rows load their form at the same time.</summary>
    Task LoadRowFormAsync(FavoriteTimeEntryRowViewModel row, CancellationToken cancellationToken);

    void BookingDateChanged(FavoriteTimeEntryRowViewModel row);

    Task HandleEntryCreatedAsync(FavoriteTimeEntryRowViewModel row, DateTime spentOn);
}

/// <summary>What an entry of today needs from the list it stands in.</summary>
public interface ITodayEntries
{
    /// <summary>The server deleted the entry.</summary>
    void Remove(TodayTimeEntryRowViewModel row);

    /// <summary>False when the entries could not be loaded or the load is no longer wanted.</summary>
    Task<bool> RefreshAsync();
}
