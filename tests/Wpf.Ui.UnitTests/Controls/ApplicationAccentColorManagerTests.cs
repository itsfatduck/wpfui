// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Media;
using Wpf.Ui.Appearance;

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
}
