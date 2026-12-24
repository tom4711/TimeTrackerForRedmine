namespace EasyRedmineTool.Desktop;

using Avalonia;
using Avalonia.Themes.Fluent;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core;

using Material.Icons.Avalonia;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Reflection;

/// <summary>The libraries named in the About page, with the versions that this build really contains.</summary>
public static class LibraryVersions
{
    public static IReadOnlyList<LibraryInfo> All { get; } =
    [
        Of("Avalonia", typeof(Application)),
        Of("Avalonia.Desktop", typeof(AppBuilderDesktopExtensions)),
        Of("Avalonia.Themes.Fluent", typeof(FluentTheme)),
        Of("Avalonia.Fonts.Inter", typeof(AppBuilderExtension)),
        Of("Material.Icons.Avalonia", typeof(MaterialIcon)),
        Of("CommunityToolkit.Mvvm", typeof(ObservableObject)),
        Of("Microsoft.Extensions.DependencyInjection", typeof(ServiceProvider)),
        Of("Microsoft.Extensions.Http", typeof(HttpClientFactoryOptions)),
        Of("Microsoft.Extensions.Logging.Console", typeof(ConsoleLoggerExtensions))
    ];

    /// <param name="contained">Any type from the package.</param>
    private static LibraryInfo Of(string package, Type contained)
    {
        var assembly = contained.Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "?";

        // Behind the plus sign is the commit that the package was built from.
        version = version.Split('+')[0];

        // Packages are named by three numbers, some assemblies add a fourth.
        return new LibraryInfo(package, Version.TryParse(version, out var numbers) ? numbers.ToString(3) : version);
    }
}
