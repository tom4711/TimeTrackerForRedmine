namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

public partial class AboutViewModel(ILinkOpener links, IReadOnlyList<LibraryInfo> libraries) : ViewModelBase
{
    public string AppName => AppInfo.AppName;

    public string Version => AppInfo.Version;

    public string GitHubUrl => AppInfo.GitHubUrl;

    public IReadOnlyList<LibraryInfo> Libraries => libraries;

    internal string LogDirectory { get; init; } = AppSettingsService.DefaultLogDirectory;

    /// <summary>The last link or folder could not be opened.</summary>
    [ObservableProperty]
    private bool openFailed;

    [RelayCommand]
    private void OpenGitHub() => OpenFailed = !links.TryOpen(AppInfo.GitHubUrl);

    [RelayCommand]
    private void OpenLogFolder()
    {
        try
        {
            // Nothing may have been logged yet.
            Directory.CreateDirectory(LogDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Report(ex);
            OpenFailed = true;
            return;
        }

        OpenFailed = !links.TryOpen(LogDirectory);
    }
}
