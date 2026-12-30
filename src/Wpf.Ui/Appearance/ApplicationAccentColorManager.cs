// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.InteropServices;
using Wpf.Ui.Interop;
using Wpf.Ui.Win32;
using static Wpf.Ui.Appearance.UISettingsRCW;

namespace Wpf.Ui.Appearance;

/// <summary>
/// Allows updating the accents used by controls in the application by swapping dynamic resources.
/// </summary>
/// <example>
/// <code lang="csharp">
/// ApplicationAccentColorManager.Apply(
///     Color.FromArgb(0xFF, 0xEE, 0x00, 0xBB),
///     ApplicationTheme.Dark,
///     false
/// );
/// </code>
/// <code lang="csharp">
/// ApplicationAccentColorManager.Apply(
///     ApplicationAccentColorManager.GetColorizationColor(),
///     ApplicationTheme.Dark,
///     false
/// );
/// </code>
/// </example>
public static class ApplicationAccentColorManager
{
    private static readonly IUISettings3? _uisettings;

    static ApplicationAccentColorManager()
    {
        try
        {
            _uisettings = GetWinRTInstance() as IUISettings3;
        }
        catch (COMException)
        {
            _uisettings = null;
        }
    }

    /// <summary>
    /// Gets the SystemAccentColor.
    /// </summary>
    public static Color SystemAccent
    {
        get
        {
            object? resource = UiApplication.Current.Resources["SystemAccentColor"];

            if (resource is Color color)
            {
                return color;
            }

            return Colors.Transparent;
        }
    }

    /// <summary>
    /// Gets the <see cref="Brush"/> of the SystemAccentColor.
    /// </summary>
    public static Brush SystemAccentBrush => new SolidColorBrush(SystemAccent);

    /// <summary>
    /// Gets the SystemAccentColorPrimary.
    /// </summary>
    public static Color PrimaryAccent
    {
        get
        {
            object? resource = UiApplication.Current.Resources["SystemAccentColorPrimary"];

            if (resource is Color color)
            {
                return color;
            }

            return Colors.Transparent;
        }
    }

    /// <summary>
    /// Gets the <see cref="Brush"/> of the SystemAccentColorPrimary.
    /// </summary>
    public static Brush PrimaryAccentBrush => new SolidColorBrush(PrimaryAccent);

    /// <summary>
    /// Gets the SystemAccentColorSecondary.
    /// </summary>
    public static Color SecondaryAccent
    {
        get
        {
            object? resource = UiApplication.Current.Resources["SystemAccentColorSecondary"];

            if (resource is Color color)
            {
                return color;
            }

            return Colors.Transparent;
        }
    }

    /// <summary>
    /// Gets the <see cref="Brush"/> of the SystemAccentColorSecondary.
    /// </summary>
    public static Brush SecondaryAccentBrush => new SolidColorBrush(SecondaryAccent);

    /// <summary>
    /// Gets the SystemAccentColorTertiary.
    /// </summary>
    public static Color TertiaryAccent
    {
        get
        {
            object? resource = UiApplication.Current.Resources["SystemAccentColorTertiary"];

            if (resource is Color color)
            {
                return color;
            }

            return Colors.Transparent;
        }
    }

    /// <summary>
    /// Gets the <see cref="Brush"/> of the SystemAccentColorTertiary.
    /// </summary>
    public static Brush TertiaryAccentBrush => new SolidColorBrush(TertiaryAccent);

    /// <summary>
    /// Gets a value indicating whether the user has enabled accent color on title bars and window borders in Windows settings.
    /// </summary>
    public static bool IsAccentColorOnTitleBarsEnabled =>
        UnsafeNativeMethods.IsAccentColorOnTitleBarsEnabled();

    /// <summary>
    /// Changes the color accents of the application based on the color entered.
    /// </summary>
    /// <param name="systemAccent">Primary accent color.</param>
    /// <param name="applicationTheme">If <see cref="ApplicationTheme.Dark"/>, the colors will be different.</param>
    /// <param name="systemGlassColor">If the color is taken from the Glass Color System, its brightness will be increased with the help of the operations on HSV space.</param>
    /// <param name="systemAccentColor">If the color is the system accent color.</param>
    public static void Apply(
        Color systemAccent,
        ApplicationTheme applicationTheme = ApplicationTheme.Light,
        bool systemGlassColor = false,
        bool systemAccentColor = false
    )
    {
        if (systemGlassColor)
        {
            // WindowGlassColor is little darker than accent color
            systemAccent = systemAccent.UpdateBrightness(6f);
        }

        if (Application.Current is not null)
        {
            ApplyAccent(UiApplication.Current.Resources, applicationTheme, systemAccent, systemAccentColor);
        }
    }

    /// <summary>
    /// Changes the color accents of the application based on the entered colors.
    /// </summary>
    /// <param name="systemAccent">Primary color.</param>
    /// <param name="primaryAccent">Alternative light or dark color.</param>
    /// <param name="secondaryAccent">Second alternative light or dark color (most used).</param>
    /// <param name="tertiaryAccent">Third alternative light or dark color.</param>
    public static void Apply(
        Color systemAccent,
        Color primaryAccent,
        Color secondaryAccent,
        Color tertiaryAccent
    )
    {
        if (Application.Current is not null)
        {
            Apply(
                UiApplication.Current.Resources,
                ApplicationThemeManager.GetAppTheme(),
                systemAccent,
                primaryAccent,
                secondaryAccent,
                tertiaryAccent
            );
        }
    }

    /// <summary>
    /// Applies system accent color to the application.
    /// </summary>
    public static void ApplySystemAccent()
    {
        Apply(GetColorizationColor(), ApplicationThemeManager.GetAppTheme(), systemAccentColor: true);
    }

    /// <summary>
    /// Gets current Desktop Window Manager colorization color.
    /// <para>It should be the color defined in the system Personalization.</para>
    /// </summary>
    public static Color GetColorizationColor()
    {
        if (GetUiColor(UIColorType.Accent) is { } accentColor)
        {
            return accentColor;
        }

        return UnsafeNativeMethods.GetAccentColor();
    }

    /// <summary>
    /// Applies Windows accent shades to a resource scope without changing other windows.
    /// </summary>
    public static void ApplySystemAccent(ResourceDictionary resources, ApplicationTheme applicationTheme)
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (applicationTheme == ApplicationTheme.HighContrast)
        {
            RemoveAccent(resources);
            return;
        }

        ApplyAccent(resources, applicationTheme, GetColorizationColor(), useSystemColors: true);
    }

    private static void ApplyAccent(
        ResourceDictionary resources,
        ApplicationTheme theme,
        Color accent,
        bool useSystemColors
    )
    {
        Color Shade(UIColorType type, float brightness, float saturation = 0f) =>
            useSystemColors && GetUiColor(type) is { } color ? color : accent.Update(brightness, saturation);

        bool dark = theme == ApplicationTheme.Dark;
        Apply(
            resources,
            theme,
            accent,
            dark ? Shade(UIColorType.AccentLight1, 17, -30f) : Shade(UIColorType.AccentDark1, -10),
            dark ? Shade(UIColorType.AccentLight2, 17, -45f) : Shade(UIColorType.AccentDark2, -25),
            dark ? Shade(UIColorType.AccentLight3, 17, -65f) : Shade(UIColorType.AccentDark3, -40)
        );
    }

    /// <summary>
    /// Applies accent colors to a resource dictionary independently of the current application.
    /// </summary>
    /// <param name="resources">The dictionary to update.</param>
    /// <param name="applicationTheme">The theme that determines the default accent fill.</param>
    /// <param name="systemAccent">The base accent color.</param>
    /// <param name="primaryAccent">The primary accent color.</param>
    /// <param name="secondaryAccent">The secondary accent color.</param>
    /// <param name="tertiaryAccent">The tertiary accent color.</param>
    public static void Apply(
        ResourceDictionary resources,
        ApplicationTheme applicationTheme,
        Color systemAccent,
        Color primaryAccent,
        Color secondaryAccent,
        Color tertiaryAccent
    )
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (applicationTheme == ApplicationTheme.HighContrast)
        {
            RemoveAccent(resources);
            return;
        }

        var palette = new AccentResources();
        bool dark = applicationTheme == ApplicationTheme.Dark;
        Color fill = dark ? secondaryAccent : primaryAccent;
        Color hover = dark ? primaryAccent : secondaryAccent;
        Color text = ForegroundFor(fill);

        // A shared brush can keep its old Color after an application dictionary swap.
        // Replace the control brushes and their colors together.
        palette.SetColor(
            "SystemAccentColor",
            systemAccent,
            "SystemAccentBrush",
            "AccentFillColorSelectedTextBackgroundBrush"
        );
        palette.SetColor(
            "SystemAccentColorPrimary",
            primaryAccent,
            "AccentTextFillColorTertiaryBrush",
            "BadgeBackground",
            "CalendarViewSelectedBackground",
            "CalendarViewSelectedBorderBrush",
            "CalendarViewTodayBackground",
            "CheckBoxCheckBackgroundFillChecked",
            "ComboBoxItemPillFillBrush",
            "HyperlinkButtonForegroundPressed",
            "InfoBarInformationalSeverityIconBackground",
            "ListBoxItemSelectedBackgroundThemeBrush",
            "ListViewItemPillFillBrush",
            "NavigationViewSelectionIndicatorForeground",
            "ProgressBarForeground",
            "ProgressRingForegroundThemeBrush",
            "RadioButtonOuterEllipseCheckedStroke",
            "RatingControlSelectedForeground",
            "SliderThumbBackground",
            "TextControlFocusedBorderBrush",
            "ThumbRateForeground",
            "ToggleButtonBackgroundChecked",
            "ToggleSwitchStrokeOn",
            "ToggleSwitchFillOn",
            "TreeViewItemSelectionIndicatorForeground"
        );
        palette["ListBoxItemSelectedBackgroundColor"] = primaryAccent;
        palette.SetColor(
            "SystemAccentColorSecondary",
            secondaryAccent,
            "AccentTextFillColorPrimaryBrush",
            "SystemFillColorAttentionBrush",
            "ComboBoxBorderBrushFocused",
            "HyperlinkButtonForeground",
            "ToggleButtonBackgroundCheckedPointerOver",
            "ToggleSwitchFillOnPointerOver",
            "ToggleSwitchStrokeOnPointerOver"
        );
        palette.SetColor(
            "SystemAccentColorTertiary",
            tertiaryAccent,
            "AccentTextFillColorSecondaryBrush",
            "HyperlinkButtonForegroundPointerOver",
            "ToggleButtonBackgroundCheckedPressed"
        );
        palette.SetColor("AccentFillColorDefault", fill, "AccentButtonBackground");
        palette.SetColor(
            "AccentFillColorSecondary",
            hover,
            "AccentButtonBackgroundPointerOver",
            "CalendarViewSelectedBackgroundPointerOver",
            "CheckBoxCheckBackgroundFillCheckedPointerOver",
            "SliderThumbBackgroundPointerOver"
        );
        palette.SetColor(
            "AccentFillColorTertiary",
            tertiaryAccent,
            "AccentButtonBackgroundPressed",
            "CheckBoxCheckBackgroundFillCheckedPressed",
            "RadioButtonOuterEllipseCheckedStrokePointerOver",
            "ToggleSwitchStrokeOnPressed",
            "ToggleSwitchFillOnPressed"
        );
        palette.SetColor("TextOnAccentFillColorPrimary", text, "AccentButtonForeground");
        palette.SetColor("TextOnAccentFillColorSecondary", Color.FromArgb(0xB3, text.R, text.G, text.B));
        palette.SetColor("TextOnAccentFillColorDisabled", Color.FromArgb(0x80, text.R, text.G, text.B));
        palette.SetColor("TextOnAccentFillColorSelectedText", ForegroundFor(systemAccent));
        palette.SetColor("AccentTextFillColorDisabled", Color.FromArgb(0x5D, text.R, text.G, text.B));
        palette.SetForeground(
            primaryAccent,
            "BadgeForeground",
            "CalendarViewTodayForeground",
            "CheckBoxCheckGlyphForeground",
            "ListBoxItemSelectedForegroundThemeBrush",
            "RadioButtonCheckGlyphFill",
            "ToggleButtonForegroundChecked",
            "ToggleSwitchKnobFillOn"
        );
        palette.SetForeground(
            secondaryAccent,
            "ToggleButtonForegroundCheckedPointerOver",
            "ToggleSwitchKnobFillOnPointerOver"
        );
        palette.SetForeground(
            hover,
            "AccentButtonForegroundPointerOver",
            "CheckBoxCheckGlyphForegroundPointerOver"
        );
        palette.SetForeground(
            tertiaryAccent,
            "AccentButtonForegroundPressed",
            "CheckBoxCheckGlyphForegroundPressed",
            "RadioButtonCheckGlyphFillPointerOver",
            "ToggleButtonForegroundCheckedPressed",
            "ToggleSwitchKnobFillOnPressed"
        );

        SetAccent(resources, palette);
    }

    internal static void RemoveAccent(ResourceDictionary resources) => SetAccent(resources, null);

    private static void SetAccent(ResourceDictionary resources, AccentResources? palette)
    {
        Collection<ResourceDictionary> layers = resources.MergedDictionaries;
        for (int i = layers.Count - 1; i >= 0; i--)
        {
            if (layers[i] is not AccentResources)
            {
                continue;
            }

            if (palette is null)
            {
                layers.RemoveAt(i);
            }
            else
            {
                layers[i] = palette;
                palette = null;
            }
        }

        if (palette is not null)
        {
            layers.Add(palette);
        }
    }

    private static Color ForegroundFor(Color fill)
    {
        double luminance = (0.2126 * fill.ScR) + (0.7152 * fill.ScG) + (0.0722 * fill.ScB);
        return (luminance + 0.05) / 0.05 >= 1.05 / (luminance + 0.05) ? Colors.Black : Colors.White;
    }

    internal static Color? GetUiColor(UIColorType colorType)
    {
        try
        {
            return _uisettings?.GetColorValue(colorType) is { } color
                ? Color.FromArgb(color.A, color.R, color.G, color.B)
                : null;
        }
        catch (COMException)
        {
            return null;
        }
    }

    /// <summary>
    ///   Gets the WinRT instance of UISettings.
    /// </summary>
    private static object? GetWinRTInstance()
    {
        if (!Utilities.IsOSWindows10OrNewer)
        {
            return null;
        }

        object? winRtInstance;

        try
        {
            winRtInstance = GetUISettingsInstance();
        }
        catch (Exception e) when (e is TypeLoadException or FileNotFoundException)
        {
            winRtInstance = null;
        }

        return winRtInstance;
    }

    private sealed class AccentResources : ResourceDictionary
    {
        internal void SetColor(string key, Color color, params ReadOnlySpan<string> brushKeys)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            this[key] = color;
            this[key + "Brush"] = brush;
            foreach (string brushKey in brushKeys)
            {
                this[brushKey] = brush;
            }
        }

        internal void SetForeground(Color background, params ReadOnlySpan<string> keys)
        {
            Brush brush = ForegroundFor(background) == Colors.White ? Brushes.White : Brushes.Black;
            foreach (string key in keys)
            {
                this[key] = brush;
            }
        }
    }
}
