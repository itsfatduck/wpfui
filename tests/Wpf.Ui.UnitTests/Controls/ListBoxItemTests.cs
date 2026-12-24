// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;

namespace Wpf.Ui.UnitTests.Controls;

public class ListBoxItemTests
{
    [Fact]
    public Task DarkSelection_HasContrastBeforeApplyingAnAccentAndTracksThePalette() =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Resources.MergedDictionaries[0] = new ThemesDictionary { Theme = ApplicationTheme.Dark };
            var item = new ListBoxItem { Content = "Center" };
            window.Content = new ListBox { Items = { item }, SelectedIndex = 0 };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var face = (Border)item.Template.FindName("Border", item);
            Color background = Assert.IsType<SolidColorBrush>(face.Background).Color;
            Color text = Assert.IsType<SolidColorBrush>(item.Foreground).Color;
            Color page = Assert
                .IsType<SolidColorBrush>(item.FindResource("ApplicationBackgroundBrush"))
                .Color;
            Assert.True(item.IsSelected);
            Assert.InRange(Contrast(text, background), 4.5, 21);
            Assert.InRange(Contrast(background, page), 3, 21);

            ApplicationAccentColorManager.Apply(
                window.Resources,
                ApplicationTheme.Dark,
                Colors.MidnightBlue,
                Colors.LightSkyBlue,
                Colors.AliceBlue,
                Colors.White
            );
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(Colors.LightSkyBlue, Assert.IsType<SolidColorBrush>(face.Background).Color);
        });

    private static double Contrast(Color first, Color second)
    {
        static double Luminance(Color color) =>
            (0.2126 * color.ScR) + (0.7152 * color.ScG) + (0.0722 * color.ScB) + 0.05;

        double ratio = Luminance(first) / Luminance(second);
        return Math.Max(ratio, 1 / ratio);
    }
}
