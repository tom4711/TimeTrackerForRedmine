namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

/// <summary>A running or paused work timer as listed outside the booking form.</summary>
public partial class ActiveTimerViewModel(int issueId, string subject, bool isRunning) : ObservableObject
{
    public int IssueId { get; } = issueId;
    public string Subject { get; } = subject;
    public bool IsRunning { get; } = isRunning;
    public string IdLabel => $"#{IssueId}";

    [ObservableProperty]
    private string elapsedText = string.Empty;
}
