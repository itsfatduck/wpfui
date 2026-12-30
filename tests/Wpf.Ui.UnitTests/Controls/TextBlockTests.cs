// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Markup;
using WpfTextBlock = System.Windows.Controls.TextBlock;

namespace Wpf.Ui.UnitTests.Controls;

public class TextBlockTests
{
    [Fact]
    public Task FontTypography_ResolvesTheStyleWhenAttached() =>
        ControlTestWindow.RunAsync(window =>
        {
            var text = new TextBlock { FontTypography = FontTypography.Title };
            window.Content = text;

            Assert.Equal(28d, text.FontSize);
            Assert.Equal(FontWeights.SemiBold, text.FontWeight);
            return Task.CompletedTask;
        });

    [Fact]
    public Task FontTypography_UsesTheCurrentScopeAndPreservesTheBaseValues() =>
        ControlTestWindow.RunAsync(window =>
        {
            var source = new WpfTextBlock { FontSize = 15 };
            var text = new TextBlock();
            text.SetBinding(
                TextBlock.FontSizeProperty,
                new Binding(nameof(source.FontSize)) { Source = source }
            );
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Light));
            text.Style = style;
            window.Content = text;

            text.FontTypography = FontTypography.Title;
            Assert.Equal(28d, text.FontSize);
            Assert.Equal(FontWeights.SemiBold, text.FontWeight);
            source.FontSize = 18;

            var scope = new System.Windows.Controls.StackPanel();
            var title = new Style(typeof(WpfTextBlock));
            title.Setters.Add(new Setter(TextBlock.FontSizeProperty, 32d));
            scope.Resources["TitleTextBlockStyle"] = title;
            window.Content = scope;
            scope.Children.Add(text);
            Assert.Equal(32d, text.FontSize);
            Assert.Equal(FontWeights.Light, text.FontWeight);

            text.FontTypography = null;
            Assert.Equal(18d, text.FontSize);
            Assert.Equal(FontWeights.Light, text.FontWeight);
            return Task.CompletedTask;
        });

    [Fact]
    public Task FontTypography_InheritsSizeAndUsesTheLastWeightOverride() =>
        ControlTestWindow.RunAsync(window =>
        {
            var title = new Style(typeof(WpfTextBlock), (Style)window.FindResource("TitleTextBlockStyle"));
            title.Setters.Add(new Setter(WpfTextBlock.FontWeightProperty, FontWeights.Light));
            title.Setters.Add(new Setter(WpfTextBlock.FontWeightProperty, FontWeights.Bold));
            window.Resources["TitleTextBlockStyle"] = title;
            var text = new TextBlock { FontSize = 15, FontTypography = FontTypography.Title };
            window.Content = text;

            Assert.Equal(28d, text.FontSize);
            Assert.Equal(FontWeights.Bold, text.FontWeight);
            text.FontTypography = null;
            Assert.Equal(15d, text.FontSize);
            return Task.CompletedTask;
        });

    [Fact]
    public Task FontTypography_LeavesNativeSiblingsAndInheritedValuesAlone() =>
        ControlTestWindow.RunAsync(window =>
        {
            var scope = new System.Windows.Controls.StackPanel();
            var native = new WpfTextBlock();
            var text = new TextBlock { FontTypography = FontTypography.Caption };
            scope.Children.Add(native);
            scope.Children.Add(text);
            window.Content = scope;

            TextElement.SetFontSize(scope, 17d);
            TextElement.SetFontWeight(scope, FontWeights.Bold);
            Assert.Equal(12d, text.FontSize);
            Assert.Equal(FontWeights.Regular, text.FontWeight);
            Assert.Equal(17d, native.FontSize);
            Assert.Equal(FontWeights.Bold, native.FontWeight);

            text.FontTypography = null;
            Assert.Equal(native.FontSize, text.FontSize);
            Assert.Equal(native.FontWeight, text.FontWeight);
            return Task.CompletedTask;
        });

    [Fact]
    public Task FontTypography_KeepsTheBaseValueForNonLiteralSetters() =>
        ControlTestWindow.RunAsync(window =>
        {
            var title = new Style(typeof(WpfTextBlock));
            title.Setters.Add(
                new Setter(TextBlock.FontSizeProperty, new DynamicResourceExtension("CustomSize"))
            );
            title.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Bold));
            window.Resources["TitleTextBlockStyle"] = title;
            var text = new TextBlock { FontSize = 19, FontTypography = FontTypography.Title };
            window.Content = text;

            Assert.Equal(19d, text.FontSize);
            Assert.Equal(FontWeights.Bold, text.FontWeight);
            return Task.CompletedTask;
        });

    [Fact]
    public Task Appearance_FollowsTheThemeAndRestoresTheBoundBrush() =>
        ControlTestWindow.RunAsync(window =>
        {
            var source = new WpfTextBlock { Foreground = Brushes.Orange };
            var text = new TextBlock();
            text.SetBinding(
                TextBlock.ForegroundProperty,
                new Binding(nameof(source.Foreground)) { Source = source }
            );
            window.Content = text;
            text.Appearance = TextColor.Secondary;
            var light = window.FindResource("TextFillColorSecondaryBrush");
            Assert.Same(light, text.Foreground);

            ThemesDictionary themes = window.Resources.MergedDictionaries.OfType<ThemesDictionary>().Single();
            themes.Theme = ApplicationTheme.Dark;
            var dark = window.FindResource("TextFillColorSecondaryBrush");
            Assert.NotSame(light, dark);
            Assert.Same(dark, text.Foreground);

            source.Foreground = Brushes.Purple;
            Assert.Same(dark, text.Foreground);
            text.Appearance = null;
            Assert.Same(Brushes.Purple, text.Foreground);
            source.Foreground = Brushes.Navy;
            Assert.Same(Brushes.Navy, text.Foreground);
            return Task.CompletedTask;
        });
}
