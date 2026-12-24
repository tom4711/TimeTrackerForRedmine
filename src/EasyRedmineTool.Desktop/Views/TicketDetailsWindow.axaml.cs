namespace EasyRedmineTool.Desktop.Views;

using Avalonia.Controls;
using Avalonia.Interactivity;

public partial class TicketDetailsWindow : Window
{
    public TicketDetailsWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
