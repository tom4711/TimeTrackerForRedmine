namespace EasyRedmineTool.Core.Models.TimeEntries;

using EasyRedmineTool.Core.Localization;

public enum TimeEntryOutcome
{
    /// <summary>The server refused the change, or the request never reached it.</summary>
    Rejected,

    Succeeded,

    /// <summary>No confirmation arrived. The change may be saved, so repeating it may book twice.</summary>
    Unknown
}

public class TimeEntryOperationResult
{
    private string _message = string.Empty;
    private LocalizedMessage _localized;

    public TimeEntryOutcome Outcome { get; set; }

    public bool Success
    {
        get => Outcome == TimeEntryOutcome.Succeeded;
        set => Outcome = value ? TimeEntryOutcome.Succeeded : TimeEntryOutcome.Rejected;
    }

    /// <summary>The result text in the active language. Setting it stores a literal (untranslated) text.</summary>
    public string Message
    {
        get => _localized.IsEmpty ? _message : _localized.Render();
        set
        {
            _message = value;
            _localized = LocalizedMessage.None;
        }
    }

    /// <summary>The result as a catalog key plus arguments (or a literal) that renders in the language active at read time.</summary>
    public LocalizedMessage Localized
    {
        get => _localized.IsEmpty ? LocalizedMessage.Literal(_message) : _localized;
        set => _localized = value;
    }
}
