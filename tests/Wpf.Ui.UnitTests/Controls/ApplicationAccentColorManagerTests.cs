// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Markup;

namespace Wpf.Ui.UnitTests.Controls;

public class ApplicationAccentColorManagerTests
{
    [Theory]
    [InlineData(ApplicationTheme.Dark)]
    [InlineData(ApplicationTheme.Light)]
    public Task Apply_UpdatesOnlyTheSuppliedDictionary(ApplicationTheme theme) =>
        ControlTestWindow.RunAsync(_ =>
        {
            Assert.Null(Application.Current);
            var marker = new object();
            var resources = new ResourceDictionary { ["Other"] = marker };
            var fallback = new ResourceDictionary();
            UiApplication.Current.Resources = fallback;

            ApplicationAccentColorManager.Apply(
                resources,
                theme,
                Colors.Orange,
                Colors.Black,
                Colors.White,
                Colors.Gold
            );

            Color fill = theme == ApplicationTheme.Dark ? Colors.White : Colors.Black;
            Assert.Equal(Colors.Orange, Assert.IsType<Color>(resources["SystemAccentColor"]));
            Assert.Equal(fill, Assert.IsType<Color>(resources["AccentFillColorDefault"]));
            SolidColorBrush brush = Assert.IsType<SolidColorBrush>(resources["AccentFillColorDefaultBrush"]);
            Assert.Equal(fill, brush.Color);
            Assert.Same(marker, resources["Other"]);
            Assert.Empty(fallback.Keys);
            return Task.CompletedTask;
        });

    [Fact]
    public Task Apply_WithoutAnApplication_LeavesFallbackResourcesAlone() =>
        ControlTestWindow.RunAsync(_ =>
        {
            Assert.Null(Application.Current);
            var fallback = new ResourceDictionary();
            UiApplication.Current.Resources = fallback;

            ApplicationAccentColorManager.Apply(Colors.Orange, ApplicationTheme.Dark);
            ApplicationAccentColorManager.Apply(Colors.Orange, Colors.White, Colors.Black, Colors.Gold);

            Assert.Empty(fallback.Keys);
            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(ApplicationTheme.Dark)]
    [InlineData(ApplicationTheme.Light)]
    public Task ReplacingAnAccent_UpdatesLiveControlsAndBrushes(ApplicationTheme theme) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Resources.MergedDictionaries[0] = new ThemesDictionary { Theme = theme };
            var button = new Button { Appearance = ControlAppearance.Primary, Content = "Save" };
            var link = new HyperlinkButton { Content = "Help" };
            var toggle = new ToggleSwitch { IsChecked = true };
            var progress = new System.Windows.Controls.ProgressBar { Value = 50 };
            window.Content = new System.Windows.Controls.StackPanel
            {
                Children = { button, link, toggle, progress },
            };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            foreach (Color fill in new[] { Colors.Gold, Colors.Blue, Colors.Gold })
            {
                ApplicationAccentColorManager.Apply(window.Resources, theme, Colors.Teal, fill, fill, fill);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

                Color text = fill == Colors.Blue ? Colors.White : Colors.Black;
                Assert.Equal(fill, ColorOf(button.Background));
                Assert.Equal(text, ColorOf(button.Foreground));
                Assert.Equal(text, ColorOf(button.PressedForeground));
                Assert.Equal(fill, ColorOf(link.Foreground));
                Assert.Equal(fill, ColorOf(toggle.Background));
                Assert.Equal(text, ColorOf(toggle.FindResource("ToggleSwitchKnobFillOn")));
                Assert.Equal(fill, ColorOf(progress.Foreground));
                Assert.Equal(fill, ColorOf(button.FindResource("SystemAccentColorPrimaryBrush")));
                Assert.Equal(Colors.Teal, ColorOf(button.FindResource("SystemAccentColorBrush")));
            }
        });

    [Theory]
    [InlineData(ApplicationTheme.Dark)]
    [InlineData(ApplicationTheme.Light)]
    public Task AccentRoles_StayDistinctWhenTheShadesDiffer(ApplicationTheme theme) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Resources.MergedDictionaries[0] = new ThemesDictionary { Theme = theme };
            var link = new HyperlinkButton { Content = "Help" };
            var toggle = new ToggleSwitch { IsChecked = true };
            window.Content = new System.Windows.Controls.StackPanel { Children = { link, toggle } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            ApplicationAccentColorManager.Apply(
                window.Resources, theme, Colors.Teal, Colors.White, Colors.Black, Colors.Gold
            );
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(Colors.Black, ColorOf(link.Foreground));
            Assert.Equal(Colors.Gold, ColorOf(link.FindResource("HyperlinkButtonForegroundPointerOver")));
            Assert.Equal(Colors.White, ColorOf(link.FindResource("HyperlinkButtonForegroundPressed")));
            Assert.Equal(Colors.White, ColorOf(toggle.Background));
            Assert.Equal(Colors.Black, ColorOf(toggle.FindResource("ToggleSwitchFillOnPointerOver")));
            Assert.Equal(Colors.White, ColorOf(toggle.FindResource("ToggleSwitchKnobFillOnPointerOver")));
            Assert.Equal(Colors.Black, ColorOf(toggle.FindResource("ToggleButtonBackgroundCheckedPointerOver")));
            Assert.Equal(Colors.White, ColorOf(toggle.FindResource("ToggleButtonForegroundCheckedPointerOver")));
            Assert.Equal(
                theme == ApplicationTheme.Light ? Colors.White : Colors.Black,
                ColorOf(toggle.FindResource("CheckBoxCheckGlyphForegroundPointerOver"))
            );
            Assert.Equal(Colors.Black, ColorOf(toggle.FindResource("CheckBoxCheckGlyphForegroundPressed")));

            ApplicationAccentColorManager.Apply(
                window.Resources, theme, Colors.Teal, Colors.White, Colors.Gold, Colors.Black
            );
            Assert.Equal(Colors.Black, ColorOf(toggle.FindResource("RadioButtonCheckGlyphFill")));
            Assert.Equal(Colors.White, ColorOf(toggle.FindResource("RadioButtonCheckGlyphFillPointerOver")));
        });

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    [InlineData("HCBlack")]
    [InlineData("HCWhite")]
    [InlineData("HC1")]
    [InlineData("HC2")]
    public Task DangerButtonAndRadioButton_KeepTheThemeForegrounds(string palette) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var theme = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Wpf.Ui;component/Resources/Theme/{palette}.xaml"),
            };
            window.Resources.MergedDictionaries[0] = theme;
            var button = new Button { Appearance = ControlAppearance.Danger, Content = "Remove" };
            window.Content = button;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            if (palette is "Dark" or "Light")
            {
                Assert.Equal(Colors.White, ColorOf(button.Foreground));
                Assert.Equal(Colors.White, ColorOf(button.PressedForeground));
                foreach (Brush brush in new[] { button.Background, button.MouseOverBackground, button.PressedBackground })
                {
                    Color fill = ColorOf(brush);
                    double luminance = (0.2126 * fill.ScR) + (0.7152 * fill.ScG) + (0.0722 * fill.ScB);
                    Assert.InRange(1.05 / (luminance + 0.05), 4.5, 21);
                }
            }
            else
            {
                Assert.Equal(ColorOf(theme["SystemColorHighlightColorBrush"]), ColorOf(button.Background));
                Assert.Equal(ColorOf(theme["SystemColorHighlightTextColorBrush"]), ColorOf(button.Foreground));
                Assert.Equal(theme["SystemColorHighlightTextColor"], ColorOf(theme["RadioButtonCheckGlyphFill"]));
                Assert.Equal(
                    theme["SystemColorButtonFaceColor"],
                    ColorOf(theme["RadioButtonCheckGlyphFillPointerOver"])
                );
            }
        });

    [Fact]
    public Task Apply_SwitchingAccentAndHighContrast_RestoresOnlyTheOwnersBrushes() =>
        ControlTestWindow.RunAsync(_ =>
        {
            var resources = new ResourceDictionary();
            var original = new ResourceDictionary { ["AccentButtonBackground"] = Brushes.Purple };
            resources.MergedDictionaries.Add(original);

            foreach (Color color in new[] { Colors.Orange, Colors.Navy })
            {
                ApplicationAccentColorManager.Apply(
                    resources, ApplicationTheme.Light, Colors.Teal, color, Colors.Gold, Colors.Red
                );

                Assert.Equal(2, resources.MergedDictionaries.Count);
                Assert.Equal(color, ColorOf(resources["AccentButtonBackground"]));
                Assert.Equal(color, ColorOf(resources["ToggleSwitchFillOn"]));
                Assert.Equal(color, ColorOf(resources["CheckBoxCheckBackgroundFillChecked"]));
                Assert.Equal(Colors.Gold, ColorOf(resources["HyperlinkButtonForeground"]));
                Assert.Equal(color, ColorOf(resources["ProgressBarForeground"]));
                Assert.Equal(color, ColorOf(resources["NavigationViewSelectionIndicatorForeground"]));
            }

            ApplicationAccentColorManager.ApplySystemAccent(resources, ApplicationTheme.HighContrast);

            Assert.Same(original, Assert.Single(resources.MergedDictionaries));
            Assert.Same(Brushes.Purple, resources["AccentButtonBackground"]);
            Assert.Null(resources["ToggleSwitchKnobFillOn"]);
            Assert.Null(resources["SystemFillColorAttentionBrush"]);
            return Task.CompletedTask;
        });

    [Fact]
    public Task Apply_RefreshingAnElementReplacesItsPreviousAccent() =>
        ControlTestWindow.RunAsync(_ =>
        {
            var app = new ResourceDictionary();
            var shared = new ResourceDictionary { ["AccentButtonBackground"] = Brushes.Purple };
            app.MergedDictionaries.Add(shared);
            UiApplication.Current.Resources = app;
            var element = new System.Windows.Controls.Border();
            var own = new ResourceDictionary { ["LocalResource"] = Brushes.Teal };
            ResourceDictionary resources = element.Resources;
            resources.MergedDictionaries.Add(own);

            foreach (Color color in new[] { Colors.Orange, Colors.Navy })
            {
                ApplicationAccentColorManager.Apply(
                    app, ApplicationTheme.Light, Colors.Teal, color, Colors.Gold, Colors.Red
                );
                ApplicationThemeManager.Apply(element);
                Assert.Equal(color, ColorOf(resources["AccentButtonBackground"]));
                Assert.Equal(3, resources.MergedDictionaries.Count);
            }

            ApplicationAccentColorManager.ApplySystemAccent(app, ApplicationTheme.HighContrast);
            ApplicationThemeManager.Apply(element);

            Assert.Same(Brushes.Purple, resources["AccentButtonBackground"]);
            Assert.Same(Brushes.Teal, resources["LocalResource"]);
            Assert.Null(resources["ToggleSwitchKnobFillOn"]);
            Assert.Collection(
                resources.MergedDictionaries,
                layer => Assert.Same(own, layer),
                layer => Assert.Same(shared, layer)
            );
            return Task.CompletedTask;
        });

    private static Color ColorOf(object brush) => Assert.IsType<SolidColorBrush>(brush).Color;
}
