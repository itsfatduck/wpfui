// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public sealed class ProgressMotionTests
{
    [Fact]
    public Task Ring_RestoresTheRequestedAngleWhenMotionStops() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var ring = new ProgressRing
            {
                Width = 18,
                Height = 18,
                IsIndeterminate = true,
                IndeterminateAngle = 137,
                CoverRingVisibility = Visibility.Collapsed,
            };
            window.Content = ring;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertStaticArc(ring, 137);

            Motion.SetIsEnabled(window, true);
            await ControlTestWindow.NextFrameAsync();
            Arc arc = VisibleArc(ring);
            Assert.True(DependencyPropertyHelper.GetValueSource(arc, Arc.EndAngleProperty).IsAnimated);
            Assert.True(Assert.IsType<RotateTransform>(arc.RenderTransform).HasAnimatedProperties);

            Motion.SetIsEnabled(window, false);
            await ControlTestWindow.NextFrameAsync();
            AssertStaticArc(ring, 137);

            ring.Progress = 25;
            ring.IsIndeterminate = false;
            Motion.SetIsEnabled(window, true);
            await ControlTestWindow.NextFrameAsync();
            AssertStaticArc(ring, 90);
        });

    [Fact]
    public Task Ring_ShowingADisabledRingDoesNotRestartEitherAnimation() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var ring = new ProgressRing { IsIndeterminate = true };
            window.Content = ring;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Arc arc = VisibleArc(ring);

            ring.Visibility = Visibility.Hidden;
            await ControlTestWindow.NextFrameAsync();
            Assert.False(IsMoving(arc));

            ring.IsEnabled = false;
            ring.Visibility = Visibility.Visible;
            await ControlTestWindow.NextFrameAsync();
            AssertStaticArc(ring, ring.IndeterminateAngle);

            ring.IsEnabled = true;
            await ControlTestWindow.NextFrameAsync();
            arc = VisibleArc(ring);
            Transform rotation = arc.RenderTransform;
            Assert.True(rotation.HasAnimatedProperties);

            ring.IsIndeterminate = false;
            await ControlTestWindow.NextFrameAsync();
            Assert.False(arc.HasAnimatedProperties);
            Assert.False(rotation.HasAnimatedProperties);
        });

    [Theory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public Task Bar_WithoutMotionShowsAPartialCueUntilProgressIsKnown(Orientation orientation) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            window.Height = 180;
            var bar = new ProgressBar
            {
                Orientation = orientation,
                Width = orientation == Orientation.Horizontal ? 240 : 6,
                Height = orientation == Orientation.Horizontal ? 6 : 92,
                Foreground = Brushes.MediumBlue,
                IsIndeterminate = true,
                Value = 35,
                Maximum = 100,
            };
            window.Content = bar;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(bar);
            Assert.True(bar.IsIndeterminate);
            Assert.Null(peer.GetPattern(PatternInterface.RangeValue));
            Border cue = VisibleCue(bar);
            Assert.False(IsMoving(cue));
            Rect bounds = cue.TransformToAncestor(bar).TransformBounds(new Rect(cue.RenderSize));
            Assert.True(bounds.Width > 0 && bounds.Height > 0);
            Assert.True(new Rect(bar.RenderSize).Contains(bounds));
            double length = orientation == Orientation.Horizontal ? bounds.Width : bounds.Height;
            Assert.True(length < 0.92 * Math.Max(bar.ActualWidth, bar.ActualHeight));

            bar.IsIndeterminate = false;
            await ControlTestWindow.NextFrameAsync();
            IRangeValueProvider range = Assert.IsAssignableFrom<IRangeValueProvider>(
                peer.GetPattern(PatternInterface.RangeValue)
            );
            Assert.True(range.IsReadOnly);
            Assert.Equal(35, range.Value);

            FrameworkElement Part(string name) =>
                Assert.IsAssignableFrom<FrameworkElement>(bar.Template.FindName(name, bar));
            double expected = Part("PART_Track").ActualWidth * 0.35;
            Assert.InRange(Part("PART_Indicator").ActualWidth, expected - 1, expected + 1);
        });

    [Fact]
    public Task Bar_DoesNotAnimateWhileHiddenOrAfterMotionStops() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var bar = new ProgressBar { IsIndeterminate = true };
            window.Content = bar;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Border cue = VisibleCue(bar);
            Assert.True(IsMoving(cue));

            bar.Visibility = Visibility.Hidden;
            await ControlTestWindow.NextFrameAsync();
            Assert.False(IsMoving(cue));

            bar.Visibility = Visibility.Visible;
            await ControlTestWindow.NextFrameAsync();
            cue = VisibleCue(bar);
            Assert.True(IsMoving(cue));

            Motion.SetIsEnabled(window, false);
            await ControlTestWindow.NextFrameAsync();
            Assert.False(IsMoving(cue));
            Assert.False(IsMoving(VisibleCue(bar)));

            Motion.SetIsEnabled(window, true);
            await ControlTestWindow.NextFrameAsync();
            cue = VisibleCue(bar);
            Assert.True(IsMoving(cue));

            bar.IsEnabled = false;
            await ControlTestWindow.NextFrameAsync();
            Assert.False(IsMoving(cue));
            Assert.False(IsMoving(VisibleCue(bar)));
        });

    private static Arc VisibleArc(ProgressRing ring) =>
        Assert.Single(Descendants(ring).OfType<Arc>(), arc => arc.IsVisible && arc.Stroke == ring.Foreground);

    private static void AssertStaticArc(ProgressRing ring, double angle)
    {
        Arc arc = VisibleArc(ring);
        Assert.Equal(angle, arc.EndAngle);
        Assert.True(arc.ActualWidth > 0 && arc.StrokeThickness > 0);
        Assert.False(IsMoving(arc));
        Assert.True(arc.RenderTransform.Value.IsIdentity);
    }

    private static bool IsMoving(FrameworkElement part) =>
        part.HasAnimatedProperties || part.RenderTransform.HasAnimatedProperties;

    private static Border VisibleCue(ProgressBar bar) =>
        Assert.Single(
            Descendants(bar).OfType<Border>(),
            part => part.IsVisible && part.Opacity > 0 && part.Background == bar.Foreground
        );

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (DependencyObject descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
