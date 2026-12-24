namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Diagnostics;

/// <param name="open">For platforms without shell execution (iOS).</param>
public sealed class LinkOpener(Action<string>? open = null) : ILinkOpener
{
    private readonly Action<string> _open = open ?? OpenWithShell;

    public bool TryOpen(string target)
    {
        try
        {
            _open(target);
            return true;
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex);
            return false;
        }
    }

    private static void OpenWithShell(string target) =>
        Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
}
