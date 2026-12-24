// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using Wpf.Ui.Controls;
using Wpf.Ui.Interop;

namespace Wpf.Ui.Appearance;

/// <summary>
/// Facilitates the management of the window background.
/// </summary>
/// <example>
/// <code lang="csharp">
/// WindowBackgroundManager.UpdateBackground(
///     observedWindow.RootVisual,
///     currentApplicationTheme,
///     observedWindow.Backdrop
/// );
/// </code>
/// </example>
public static class WindowBackgroundManager
{
    /// <summary>
    /// Tries to apply dark theme to <see cref="Window"/>.
    /// </summary>
    public static void ApplyDarkThemeToWindow(Window? window) => SetDarkMode(window, true);

    /// <summary>
    /// Removes the dark theme from a window.
    /// </summary>
    public static void RemoveDarkThemeFromWindow(Window? window) => SetDarkMode(window, false);

    private static void SetDarkMode(Window? window, bool enabled)
    {
        if (window is null)
        {
            return;
        }

        if (window.IsLoaded)
        {
            _ = enabled
                ? UnsafeNativeMethods.ApplyWindowDarkMode(window)
                : UnsafeNativeMethods.RemoveWindowDarkMode(window);
            return;
        }

        window.Loaded -= OnDarkLoaded;
        window.Loaded -= OnLightLoaded;
        window.Loaded += enabled ? OnDarkLoaded : OnLightLoaded;
    }

    private static void OnDarkLoaded(object sender, RoutedEventArgs args)
    {
        var window = (Window)sender;
        window.Loaded -= OnDarkLoaded;
        _ = UnsafeNativeMethods.ApplyWindowDarkMode(window);
    }

    private static void OnLightLoaded(object sender, RoutedEventArgs args)
    {
        var window = (Window)sender;
        window.Loaded -= OnLightLoaded;
        _ = UnsafeNativeMethods.RemoveWindowDarkMode(window);
    }

    [Obsolete("Use UpdateBackground(Window, ApplicationTheme, WindowBackdropType) instead.")]
    public static void UpdateBackground(
        Window? window,
        ApplicationTheme applicationTheme,
        WindowBackdropType backdrop,
        bool forceBackground
    )
    {
        UpdateBackground(window, applicationTheme, backdrop);
    }

    /// <summary>
    /// Forces change to application background. Required if custom background effect was previously applied.
    /// </summary>
    public static void UpdateBackground(
        Window? window,
        ApplicationTheme applicationTheme,
        WindowBackdropType backdrop
    )
    {
        if (window is null)
        {
            return;
        }

        if (applicationTheme == ApplicationTheme.HighContrast)
        {
            backdrop = WindowBackdropType.None;
        }

        ApplyToWindow(window);
        foreach (Window owned in window.OwnedWindows)
        {
            ApplyToWindow(owned);
        }

        void ApplyToWindow(Window target)
        {
            _ = WindowBackdrop.RemoveBackdrop(target);

            // DWM needs a transparent client area for system backdrops. Older Windows uses the theme brush.
            if (Win32.Utilities.IsOSWindows11Insider1OrNewer && backdrop != WindowBackdropType.None)
            {
                _ = WindowBackdrop.RemoveBackground(target);
            }

            _ = WindowBackdrop.ApplyBackdrop(target, backdrop);
            SetDarkMode(target, applicationTheme == ApplicationTheme.Dark);
            _ = WindowBackdrop.RemoveTitlebarBackground(target);
        }
    }
}
