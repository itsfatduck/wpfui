// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class HighContrastTests
{
    [Fact]
    public Task DarkButton_UsesTheHostFillResource() =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Resources["ControlStrongFillColorDark"] = Colors.MidnightBlue;
            var button = new Wpf.Ui.Controls.Button { Appearance = ControlAppearance.Dark };
            window.Content = button;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(Colors.MidnightBlue, Assert.IsType<SolidColorBrush>(button.Background).Color);
            window.Resources["ControlStrongFillColorDark"] = Colors.Indigo;
            Assert.Equal(Colors.Indigo, Assert.IsType<SolidColorBrush>(button.Background).Color);
        });

    [Theory]
    [InlineData("HC1")]
    [InlineData("HC2")]
    [InlineData("HCBlack")]
    [InlineData("HCWhite")]
    public Task StatusFillsAndInverseText_UseTheHighlightPair(string theme) =>
        ControlTestWindow.RunAsync(_ =>
        {
            var palette = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Wpf.Ui;component/Resources/Theme/{theme}.xaml"),
            };
            Color ColorOf(string key) => Assert.IsType<SolidColorBrush>(palette[key]).Color;

            Color highlight = ColorOf("SystemColorHighlightColorBrush");
            Color highlightText = ColorOf("SystemColorHighlightTextColorBrush");
            Assert.Equal(highlight, ColorOf("SystemFillColorAttentionBrush"));
            Assert.Equal(highlight, ColorOf("SystemFillColorSuccessBrush"));
            Assert.Equal(highlight, ColorOf("SystemFillColorCautionBrush"));
            Assert.Equal(highlight, ColorOf("SystemFillColorCriticalBrush"));
            Assert.Equal(highlightText, ColorOf("TextFillColorInverseBrush"));
            Color surface = ColorOf("SystemColorWindowColorBrush");
            foreach (string key in palette.Keys.OfType<string>())
            {
                if (key.StartsWith("SystemFillColor", StringComparison.Ordinal)
                    && key.EndsWith("BackgroundBrush", StringComparison.Ordinal))
                {
                    Assert.Equal(surface, ColorOf(key));
                }
            }

            return Task.CompletedTask;
        });

    [Theory]
    [InlineData("HC1")]
    [InlineData("HC2")]
    [InlineData("HCBlack")]
    [InlineData("HCWhite")]
    public Task SwitchTheme_PreservesTrackAndPressedGlyphContrast(string theme) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var toggle = new ToggleSwitch { IsChecked = true, IsEnabled = false };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Rectangle track = Assert.IsType<Rectangle>(
                toggle.Template.FindName("ActiveToggleRectangle", toggle)
            );
            Collection<ResourceDictionary> dictionaries = window.Resources.MergedDictionaries;
            ResourceDictionary original = dictionaries[0];
            dictionaries[0] = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Wpf.Ui;component/Resources/Theme/{theme}.xaml"),
            };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Color ColorOf(string key) => Assert.IsType<SolidColorBrush>(window.FindResource(key)).Color;

            Assert.Equal(ColorOf("SystemColorHighlightColorBrush"), ColorOf("SystemFillColorAttentionBrush"));
            Assert.Equal(ColorOf("SystemColorWindowColorBrush"), ColorOf("AccentFillColorDisabledBrush"));
            Assert.True(track.StrokeThickness > 0);
            Assert.Equal(
                ColorOf("ToggleSwitchStrokeOnDisabled"),
                Assert.IsType<SolidColorBrush>(track.Stroke).Color
            );
            Assert.NotEqual(ColorOf("ToggleSwitchFillOnDisabled"), ColorOf("ToggleSwitchStrokeOnDisabled"));
            Assert.Equal(
                ColorOf("CheckBoxCheckBackgroundFillChecked"),
                ColorOf("CheckBoxCheckBackgroundFillCheckedPressed")
            );
            Assert.NotEqual(
                ColorOf("CheckBoxCheckGlyphForeground"),
                ColorOf("CheckBoxCheckBackgroundFillCheckedPressed")
            );
            Assert.Equal(
                ColorOf("SystemColorWindowTextColorBrush"),
                ColorOf("KeyboardFocusBorderColorBrush")
            );

            dictionaries[0] = original;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0, track.StrokeThickness);
        });
}
