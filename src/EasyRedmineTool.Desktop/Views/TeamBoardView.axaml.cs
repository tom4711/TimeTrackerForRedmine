namespace EasyRedmineTool.Desktop.Views;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.ViewModels;

using System.Threading.Tasks;

public partial class TeamBoardView : UserControl
{
    public TeamBoardView()
    {
        InitializeComponent();
        // On the way down: a list keeps Enter for its selection.
        AddHandler(KeyDownEvent, OnCardKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnCardDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Control { DataContext: TeamBoardCard card }) return;

        e.Handled = true;
        ShowDetailsAsync(card).Forget();
    }

    private void OnCardKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.Source is not Control { DataContext: TeamBoardCard card }) return;

        e.Handled = true;
        ShowDetailsAsync(card).Forget();
    }

    private async Task ShowDetailsAsync(TeamBoardCard card)
    {
        if (DataContext is not TeamBoardViewModel board
            || await board.LoadDetailsAsync(card.Id) is not { } details
            || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        await new TicketDetailsWindow { DataContext = details }.ShowDialog(owner);
    }
}
