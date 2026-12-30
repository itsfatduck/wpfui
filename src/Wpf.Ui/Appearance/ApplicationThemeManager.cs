// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Wpf.Ui.Controls;

namespace Wpf.Ui.Appearance;

/// <summary>
/// Allows to manage the application theme by swapping resource dictionaries containing dynamic resources with color information.
/// </summary>
/// <example>
/// <code lang="csharp">
/// ApplicationThemeManager.Apply(
///     ApplicationTheme.Light
/// );
/// </code>
/// <code lang="csharp">
/// if (ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark)
/// {
///     ApplicationThemeManager.Apply(
///         ApplicationTheme.Light
///     );
/// }
/// </code>
/// <code>
/// ApplicationThemeManager.Changed += (theme, accent) =>
/// {
///     Debug.WriteLine($"Application theme changed to {theme.ToString()}");
/// };
/// </code>
/// </example>
public static class ApplicationThemeManager
{
    private static ApplicationTheme _cachedApplicationTheme = ApplicationTheme.Unknown;

    internal const string LibraryNamespace = "wpf.ui;";

    internal const string ThemesDictionaryPath = "pack://application:,,,/Wpf.Ui;component/Resources/Theme/";

    /// <summary>
    /// Event triggered when the application's theme is changed.
    /// </summary>
    public static event ThemeChangedEvent? Changed;

    /// <summary>
    /// Gets a value that indicates whether the application is currently using the high contrast theme.
    /// </summary>
    /// <returns><see langword="true"/> if application uses high contrast theme.</returns>
    public static bool IsHighContrast() => GetAppTheme() == ApplicationTheme.HighContrast;

    /// <summary>
    /// Gets a value that indicates whether the Windows is currently using the high contrast theme.
    /// </summary>
    /// <returns><see langword="true"/> if system uses high contrast theme.</returns>
    public static bool IsSystemHighContrast() => SystemThemeManager.HighContrast;

    internal static Uri GetThemeDictionaryUri(ApplicationTheme theme)
    {
        if (theme == ApplicationTheme.HighContrast)
        {
            SystemThemeManager.UpdateSystemThemeCache();
        }

        string name = theme switch
        {
            ApplicationTheme.Dark => "Dark",
            ApplicationTheme.HighContrast => GetSystemTheme() switch
            {
                SystemTheme.HC1 => "HC1",
                SystemTheme.HC2 => "HC2",
                SystemTheme.HCBlack => "HCBlack",
                _ => "HCWhite",
            },
            _ => "Light",
        };

        return new Uri($"{ThemesDictionaryPath}{name}.xaml", UriKind.Absolute);
    }

    /// <summary>
    /// Changes the current application theme.
    /// </summary>
    /// <param name="applicationTheme">Theme to set.</param>
    /// <param name="backgroundEffect">Whether the custom background effect should be applied.</param>
    /// <param name="updateAccent">Whether the color accents should be changed.</param>
    public static void Apply(
        ApplicationTheme applicationTheme,
        WindowBackdropType backgroundEffect = WindowBackdropType.Mica,
        bool updateAccent = true
    )
    {
        if (applicationTheme == ApplicationTheme.Unknown)
        {
            return;
        }

        if (applicationTheme == ApplicationTheme.HighContrast)
        {
            ApplicationAccentColorManager.RemoveAccent(UiApplication.Current.Resources);
        }
        else if (updateAccent)
        {
            ApplicationAccentColorManager.Apply(
                ApplicationAccentColorManager.GetColorizationColor(),
                applicationTheme,
                false
            );
        }

        ResourceDictionaryManager appDictionaries = new(LibraryNamespace);
        Uri themeDictionaryUri = GetThemeDictionaryUri(applicationTheme);
        bool isUpdated = appDictionaries.UpdateDictionary("theme", themeDictionaryUri);

        System.Diagnostics.Debug.WriteLine(
            $"INFO | {typeof(ApplicationThemeManager)} tries to update theme to {themeDictionaryUri} ({applicationTheme}): {isUpdated}",
            nameof(ApplicationThemeManager)
        );

        if (!isUpdated)
        {
            return;
        }

        if (applicationTheme != ApplicationTheme.HighContrast)
        {
            SystemThemeManager.UpdateSystemThemeCache();
        }

        _cachedApplicationTheme = applicationTheme;

        Changed?.Invoke(applicationTheme, ApplicationAccentColorManager.SystemAccent);

        if (UiApplication.Current.MainWindow is Window mainWindow)
        {
            WindowBackgroundManager.UpdateBackground(mainWindow, applicationTheme, backgroundEffect);
        }
    }

    /// <summary>
    /// Applies Resources in the <paramref name="frameworkElement"/>.
    /// </summary>
    public static void Apply(FrameworkElement frameworkElement)
    {
        if (frameworkElement is null)
        {
            return;
        }

        ResourceDictionary app = UiApplication.Current.Resources;
        ResourceDictionary target = frameworkElement.Resources;
        if (ReferenceEquals(target, app))
        {
            return;
        }

        ApplicationAccentColorManager.RemoveAccent(target);
        Collection<ResourceDictionary> layers = target.MergedDictionaries;
        for (int i = layers.Count - 1; i >= 0; i--)
        {
            ResourceDictionary layer = layers[i];
            if (
                app.MergedDictionaries.Contains(layer)
                || layer.Source?.ToString().Contains(LibraryNamespace, StringComparison.OrdinalIgnoreCase) == true
            )
            {
                layers.RemoveAt(i);
            }
        }

        foreach (ResourceDictionary layer in app.MergedDictionaries)
        {
            layers.Add(layer);
        }

        foreach (System.Collections.DictionaryEntry resource in app)
        {
            target[resource.Key] = resource.Value;
        }
    }

    public static void ApplySystemTheme()
    {
        ApplySystemTheme(true);
    }

    public static void ApplySystemTheme(bool updateAccent)
    {
        SystemThemeManager.UpdateSystemThemeCache();
        Apply(GetSystemAppMode(), updateAccent: updateAccent);
    }

    private static ApplicationTheme GetSystemAppMode()
    {
        if (SystemThemeManager.HighContrast)
        {
            return ApplicationTheme.HighContrast;
        }

        // Windows lets users choose a different app mode without changing the .theme file.
        if (ApplicationAccentColorManager.GetUiColor(UISettingsRCW.UIColorType.Foreground) is { } foreground)
        {
            return (5 * foreground.G) + (2 * foreground.R) + foreground.B > 1024
                ? ApplicationTheme.Dark
                : ApplicationTheme.Light;
        }

        return GetSystemTheme() is SystemTheme.Dark or SystemTheme.CapturedMotion or SystemTheme.Glow
            ? ApplicationTheme.Dark
            : ApplicationTheme.Light;
    }

    /// <summary>
    /// Gets currently set application theme.
    /// </summary>
    /// <returns><see cref="ApplicationTheme.Unknown"/> if something goes wrong.</returns>
    public static ApplicationTheme GetAppTheme()
    {
        if (_cachedApplicationTheme == ApplicationTheme.Unknown)
        {
            FetchApplicationTheme();
        }

        return _cachedApplicationTheme;
    }

    /// <summary>
    /// Gets currently set system theme.
    /// </summary>
    /// <returns><see cref="SystemTheme.Unknown"/> if something goes wrong.</returns>
    public static SystemTheme GetSystemTheme()
    {
        return SystemThemeManager.GetCachedSystemTheme();
    }

    /// <summary>
    /// Gets a value that indicates whether the application is matching the system theme.
    /// </summary>
    /// <returns><see langword="true"/> if the application has the same theme as the system.</returns>
    public static bool IsAppMatchesSystem() => GetAppTheme() == GetSystemAppMode();

    /// <summary>
    /// Checks if the application and the operating system are currently working in a dark theme.
    /// </summary>
    public static bool IsMatchedDark() => GetAppTheme() == ApplicationTheme.Dark && IsAppMatchesSystem();

    /// <summary>
    /// Checks if the application and the operating system are currently working in a light theme.
    /// </summary>
    public static bool IsMatchedLight() => GetAppTheme() == ApplicationTheme.Light && IsAppMatchesSystem();

    /// <summary>
    /// Tries to guess the currently set application theme.
    /// </summary>
    private static void FetchApplicationTheme()
    {
        ResourceDictionaryManager appDictionaries = new(LibraryNamespace);
        ResourceDictionary? themeDictionary = appDictionaries.GetDictionary("theme");

        if (themeDictionary?.Source is not { } source)
        {
            return;
        }

        string name = System.IO.Path.GetFileNameWithoutExtension(source.OriginalString);
        _cachedApplicationTheme = name.ToUpperInvariant() switch
        {
            "LIGHT" => ApplicationTheme.Light,
            "DARK" => ApplicationTheme.Dark,
            "HC1" or "HC2" or "HCBLACK" or "HCWHITE" or "HIGHCONTRAST" => ApplicationTheme.HighContrast,
            _ => ApplicationTheme.Unknown,
        };
    }
}
