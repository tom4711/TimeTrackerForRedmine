namespace EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Opens web pages and folders with the platform's handler.</summary>
public interface ILinkOpener
{
    /// <summary>False when nothing could be opened, for example without a default browser.</summary>
    bool TryOpen(string target);
}
