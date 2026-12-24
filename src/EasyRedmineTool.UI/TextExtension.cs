namespace EasyRedmineTool.UI;

using Avalonia.Data;
using Avalonia.Data.Core;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Markup.Xaml.MarkupExtensions.CompiledBindings;
using EasyRedmineTool.Core.Localization;

/// <summary>
/// A translated text that follows the UI language: <c>{ui:Text {x:Static loc:TextKeys.SettingsTitle}}</c>.
/// Naming the key through <see cref="TextKeys"/> makes a wrong one a build error.
/// </summary>
public sealed class TextExtension(string key)
{
    public BindingBase ProvideValue()
    {
        // The path that the XAML compiler builds itself: no reflection, and it listens to UiText weakly.
        var text = new ClrPropertyInfo("Item[]", source => ((UiText)source)[key], setter: null, typeof(string));
        var path = new CompiledBindingPathBuilder()
            .Property(text, PropertyInfoAccessorFactory.CreateInpcPropertyAccessor)
            .Build();
        return new CompiledBinding(path) { Source = UiText.Instance, Mode = BindingMode.OneWay };
    }
}
