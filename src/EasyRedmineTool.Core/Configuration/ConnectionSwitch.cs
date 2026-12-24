namespace EasyRedmineTool.Core.Configuration;

/// <summary>Rules for changing the server or the key: data of one connection never shows up in another one.</summary>
internal static class ConnectionSwitch
{
    public static AppSettings Apply(AppSettings previous, AppSettings updated)
    {
        var from = previous.GetConnection();
        var to = updated.GetConnection();
        if (from.Id == to.Id)
        {
            return updated;
        }

        var profile = updated.Connection.WithoutData();
        if (from.IsDemo && previous.ParkedConnection is { } parked && parked.ToConnection().Id == to.Id)
        {
            profile = parked with { BaseUrl = profile.BaseUrl, ApiKey = profile.ApiKey };
        }

        return updated with
        {
            Connection = profile,
            ParkedConnection = !to.IsDemo ? null
                : from.IsDemo || !previous.Connection.IsConfigured ? previous.ParkedConnection
                : previous.Connection,
            CachedTickets = []
        };
    }
}
