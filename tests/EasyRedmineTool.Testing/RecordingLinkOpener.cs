namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Opens nothing and remembers what was asked for.</summary>
public sealed class RecordingLinkOpener : ILinkOpener
{
    public bool Fails { get; set; }

    public List<string> Opened { get; } = [];

    public bool TryOpen(string target)
    {
        Opened.Add(target);
        return !Fails;
    }
}
