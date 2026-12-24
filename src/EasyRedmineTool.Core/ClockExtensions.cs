namespace EasyRedmineTool.Core;

internal static class ClockExtensions
{
    /// <summary>The current calendar day.</summary>
    public static DateTime Today(this TimeProvider clock) => clock.GetLocalNow().Date;
}
