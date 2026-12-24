namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using EasyRedmineTool.Core.Localization;

/// <summary>A choice for the default activity.</summary>
/// <param name="name">As on the server; null takes the first activity that a ticket offers.</param>
public sealed class ActivityOption(string? name) : ObservableObject
{
    public string? Name { get; } = name;

    public string Label => Name ?? UiText.Instance[TextKeys.SettingsFirstActivity];

    public void RefreshLabel() => OnPropertyChanged(nameof(Label));
}
