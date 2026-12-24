namespace EasyRedmineTool.Core.Services.Interfaces;

using EasyRedmineTool.Core.Localization;

/// <summary>A displayable persistence error that never includes credentials or serialized settings.</summary>
public sealed class PersistenceFailedEventArgs(LocalizedMessage message) : EventArgs
{
    public LocalizedMessage Message { get; } = message;
}
