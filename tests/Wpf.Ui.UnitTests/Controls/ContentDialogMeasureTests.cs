// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class ContentDialogMeasureTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(24)]
    public Task BothLimits_ConstrainTheSurfaceWithoutChangingTheCallersValues(double padding) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            window.Width = 860;
            window.Height = 600;
            var host = new ContentDialogHost();
            window.Content = host;
            var dialog = new ContentDialog(host)
            {
                Title = "Review",
                Padding = new Thickness(padding),
                Content = new Border { Width = 720, Height = 740 },
                DialogMaxWidth = 480,
                DialogMaxHeight = 340,
            };
            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var surface = (Border)dialog.Template.FindName("DialogSurface", dialog);
            var viewer = (ScrollViewer)dialog.Template.FindName("PART_ContentScroll", dialog);
            Assert.Equal(480, dialog.DialogMaxWidth);
            Assert.Equal(340, dialog.DialogMaxHeight);
            Assert.InRange(surface.ActualWidth, 479, 481);
            Assert.InRange(surface.ActualHeight, 339, 341);
            Assert.True(viewer.ScrollableHeight > 0 && viewer.IsTabStop);

            dialog.DialogMaxWidth = 360;
            dialog.DialogMaxHeight = 280;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(360, dialog.DialogMaxWidth);
            Assert.Equal(280, dialog.DialogMaxHeight);
            Assert.InRange(surface.ActualWidth, 359, 361);
            Assert.InRange(surface.ActualHeight, 279, 281);
            Assert.True(viewer.ScrollableHeight > 0 && viewer.IsTabStop);
            dialog.DialogMaxWidth = 520;
            dialog.DialogMaxHeight = 400;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.InRange(surface.ActualWidth, 519, 521);
            Assert.InRange(surface.ActualHeight, 399, 401);

            dialog.DialogWidth = 400;
            dialog.DialogHeight = 300;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.InRange(surface.ActualWidth, 399, 401);
            Assert.InRange(surface.ActualHeight, 299, 301);
            dialog.ClearValue(ContentDialog.DialogWidthProperty);
            dialog.ClearValue(ContentDialog.DialogHeightProperty);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.InRange(surface.ActualWidth, 519, 521);
            Assert.InRange(surface.ActualHeight, 399, 401);
            dialog.Hide();
            Assert.Equal(ContentDialogResult.None, await showing);
        });

    [Fact]
    public Task BoundAutoSize_AllowsLaterExplicitLimitsWithoutLosingTheBinding() =>
        ControlTestWindow.RunAsync(window =>
        {
            var source = new Border();
            var dialog = new ContentDialog
            {
                Style = (Style)window.FindResource(typeof(ContentDialog)),
                DialogMargin = new Thickness(0),
                DialogMaxWidth = 540,
                DialogMaxHeight = 400,
                Content = new Border { Width = 800, Height = 760 },
            };
            dialog.SetBinding(ContentDialog.DialogWidthProperty, new Binding("Width") { Source = source });
            dialog.SetBinding(ContentDialog.DialogHeightProperty, new Binding("Height") { Source = source });
            var available = new Size(860, 600);

            dialog.Measure(available);
            Assert.InRange(dialog.DesiredSize.Width, 539, 541);
            Assert.InRange(dialog.DesiredSize.Height, 399, 401);
            source.Width = 400;
            source.Height = 280;
            dialog.Measure(available);
            Assert.InRange(dialog.DesiredSize.Width, 399, 401);
            Assert.InRange(dialog.DesiredSize.Height, 279, 281);
            source.Width = double.NaN;
            source.Height = double.NaN;
            dialog.Measure(available);
            Assert.InRange(dialog.DesiredSize.Width, 539, 541);
            Assert.InRange(dialog.DesiredSize.Height, 399, 401);
            Assert.True(double.IsNaN(dialog.DialogWidth));
            Assert.True(double.IsNaN(dialog.DialogHeight));
            return Task.CompletedTask;
        });

    [Fact]
    public Task LegacyHost_StretchesTheMaskButKeepsTheSurfaceWithinTheRequestedWidth() =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Width = 880;
            window.Height = 600;
            Motion.SetIsEnabled(window, false);
            var dialog = new ContentDialog { Content = "Ready" };
            var presenter = new ContentPresenter { Content = dialog };
            window.Content = presenter;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var root = (Grid)dialog.Template.FindName("DialogRootGrid", dialog);
            var surface = (Border)dialog.Template.FindName("DialogSurface", dialog);
            Assert.True(dialog.IsLegacyHost);
            Assert.Equal(presenter.ActualWidth, root.ActualWidth);
            Assert.InRange(surface.ActualWidth, 1, 400);

            dialog.Content = new Border { Width = 700 };
            dialog.DialogWidth = 400;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(presenter.ActualWidth, root.ActualWidth);
            Assert.InRange(surface.ActualWidth, 399, 401);
        });

    [Theory]
    [InlineData(35, 100)]
    [InlineData(-16, 24)]
    public Task TightMargins_DoNotProduceNegativeDimensions(double margin, double maximum) =>
        ControlTestWindow.RunAsync(window =>
        {
            var dialog = new ContentDialog
            {
                Style = (Style)window.FindResource(typeof(ContentDialog)),
                Padding = new Thickness(0),
                DialogMargin = new Thickness(margin),
                DialogMaxWidth = maximum,
                DialogMaxHeight = maximum,
                Content = "Review",
            };
            dialog.Measure(new Size(40, 32));
            Assert.InRange(dialog.DialogWidth, 0, maximum);
            Assert.InRange(dialog.DialogHeight, 0, maximum);
            return Task.CompletedTask;
        });
}
