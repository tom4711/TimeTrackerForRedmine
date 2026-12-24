namespace EasyRedmineTool.Core.ViewModels;

using EasyRedmineTool.Core.Localization;

/// <summary>The line above a ticket list that says how many tickets it shows.</summary>
public static class TicketListScope
{
    /// <param name="narrowed">A search or filter is active, so fewer than all tickets may be shown.</param>
    public static LocalizedMessage Describe(int total, int shown, bool narrowed, bool favorites = false) => total switch
    {
        0 => LocalizedMessage.FromKey(favorites ? TextKeys.BookingScopeNoFavorites : TextKeys.TicketsScopeNone),
        _ when narrowed && shown != total => LocalizedMessage.FromKey(
            favorites ? TextKeys.BookingScopeFavoritesFiltered : TextKeys.TicketsScopeFiltered, shown, total),
        1 => LocalizedMessage.FromKey(favorites ? TextKeys.BookingScopeFavoritesOne : TextKeys.TicketsScopeOne),
        _ => LocalizedMessage.FromKey(favorites ? TextKeys.BookingScopeFavoritesMany : TextKeys.TicketsScopeMany, total)
    };
}
