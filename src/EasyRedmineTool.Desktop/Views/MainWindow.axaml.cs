namespace EasyRedmineTool.Desktop.Views;

using Avalonia.Controls;
using Avalonia.Threading;

using EasyRedmineTool.Desktop.ViewModels;

using System;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };

    public MainWindow()
    {
        InitializeComponent();
        _clock.Tick += (_, _) => (DataContext as MainWindowViewModel)?.TimeEntriesViewModel.TickTimers();
        Opened += (_, _) => _clock.Start();
        Closed += (_, _) => _clock.Stop();
    }
}
