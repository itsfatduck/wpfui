// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicScrollBar = Wpf.Ui.Controls.DynamicScrollBar;
using Motion = Wpf.Ui.Controls.Motion;

namespace Wpf.Ui.UnitTests.Controls;

public sealed class ScrollBarTests
{
    [Theory]
    [InlineData(Orientation.Vertical, false)]
    [InlineData(Orientation.Horizontal, false)]
    [InlineData(Orientation.Vertical, true)]
    [InlineData(Orientation.Horizontal, true)]
    public Task Thumb_AcceptsDragsAcrossTheTrackBeforeHover(Orientation axis, bool dynamicBar) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            ScrollBar bar = dynamicBar ? new DynamicScrollBar { IsScrolling = true } : new ScrollBar();
            bar.Orientation = axis;
            bar.ViewportSize = 30;
            bar.Maximum = 90;
            bar.Value = 40;
            window.Height = 260;
            window.Content = bar;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Thumb thumb = bar.Track.Thumb;
            Point middle = thumb.TranslatePoint(
                new Point(thumb.ActualWidth / 2, thumb.ActualHeight / 2),
                bar
            );
            foreach (int side in new[] { -5, 5 })
            {
                Point point =
                    axis == Orientation.Vertical
                        ? new Point(middle.X + side, middle.Y)
                        : new Point(middle.X, middle.Y + side);
                DependencyObject? hit = bar.InputHitTest(point) as DependencyObject;
                while (hit != null && hit != thumb && hit != bar)
                {
                    hit = VisualTreeHelper.GetParent(hit);
                }

                Assert.Same(thumb, hit);
            }
        });

    [Theory]
    [InlineData(Orientation.Vertical)]
    [InlineData(Orientation.Horizontal)]
    public Task DynamicTrack_MotionCanStopWithoutReplayingTheFade(Orientation axis) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var bar = new DynamicScrollBar
            {
                Orientation = axis,
                ViewportSize = 30,
                Maximum = 90,
                Timeout = 0,
            };
            window.Content = bar;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0, bar.Track.Opacity);

            bar.IsScrolling = true;
            Motion.SetIsEnabled(window, false);
            Assert.Equal(1, bar.Track.Opacity);
            Assert.False(bar.Track.HasAnimatedProperties);

            bar.IsScrolling = false;
            Assert.Equal(0, bar.Track.Opacity);
            Motion.SetIsEnabled(window, true);
            Assert.Equal(0, bar.Track.Opacity);
            Assert.False(bar.Track.HasAnimatedProperties);
        });
}
