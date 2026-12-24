namespace EasyRedmineTool.Desktop.Tests;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.UI;

public sealed class TextExtensionTests
{
    [AvaloniaFact]
    public void Shows_the_text_and_follows_the_language()
    {
        try
        {
            var block = new TextBlock();
            block.Bind(TextBlock.TextProperty, new TextExtension(TextKeys.SettingsFirstActivity).ProvideValue());
            Assert.Equal("Erste verfügbare", block.Text);

            UiLanguages.Use("en");

            Assert.Equal(UiText.Instance[TextKeys.SettingsFirstActivity], block.Text);
            Assert.NotEqual("Erste verfügbare", block.Text);
        }
        finally
        {
            UiLanguages.Use("de");
        }
    }

    [AvaloniaFact]
    public void Does_not_keep_closed_views_alive()
    {
        var reference = Create();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(reference.IsAlive);

        static WeakReference Create()
        {
            var block = new TextBlock();
            block.Bind(TextBlock.TextProperty, new TextExtension(TextKeys.SettingsFirstActivity).ProvideValue());
            return new WeakReference(block);
        }
    }
}
