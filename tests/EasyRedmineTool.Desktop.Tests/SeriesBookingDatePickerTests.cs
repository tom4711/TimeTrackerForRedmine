namespace EasyRedmineTool.Desktop.Tests;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Desktop.Views;
using System.Globalization;

public sealed class SeriesBookingDatePickerTests
{
    [AvaloniaFact]
    public async Task Closed_date_text_follows_the_active_language()
    {
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        UiLanguages.Use("de");
        var settings = new MemorySettings(new AppSettings());
        using var viewModel = new SeriesBookingViewModel(settings, new TimeEntryServiceStub(), new(new TimeEntryServiceStub()));
        viewModel.FromDate = new DateTime(2026, 12, 3);
        viewModel.ToDate = new DateTime(2026, 12, 3);
        var view = new SeriesBookingView { DataContext = viewModel };
        var window = new Window { Width = 1100, Height = 800, Content = view };
        try
        {
            window.Show();
            await SettleAsync(window);

            AssertParts(view, day: "03", month: "12", year: "2026");

            UiLanguages.Use("en");
            await SettleAsync(window);

            AssertParts(view, day: "3", month: "Dec", year: "2026");
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
            window.Close();
        }
    }

    private static void AssertParts(SeriesBookingView view, string day, string month, string year)
    {
        var pickers = view.GetVisualDescendants().OfType<DatePicker>().ToList();
        Assert.Equal(2, pickers.Count);
        foreach (var picker in pickers)
        {
            Assert.Equal(day, Part(picker, "PART_DayTextBlock"));
            Assert.Equal(month, Part(picker, "PART_MonthTextBlock"));
            Assert.Equal(year, Part(picker, "PART_YearTextBlock"));
            Assert.DoesNotContain("Dezember", month, StringComparison.Ordinal);
            Assert.DoesNotContain("December", month, StringComparison.Ordinal);
        }
    }

    private static string Part(DatePicker picker, string name) =>
        picker.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == name).Text ?? string.Empty;

    private static async Task SettleAsync(Window window)
    {
        for (var pass = 0; pass < 8; pass++)
        {
            window.UpdateLayout();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
    }
}
