// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CardExpander = Wpf.Ui.Controls.CardExpander;
using Motion = Wpf.Ui.Controls.Motion;

namespace Wpf.Ui.UnitTests.Controls;

public class ExpanderTests
{
    [Fact]
    public Task Header_HonorsCustomExpanderPadding() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var expander = new Expander { Header = "Details", Padding = new Thickness(3, 7, 9, 11) };
            window.Content = expander;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var toggle = (ToggleButton)expander.Template.FindName("HeaderSite", expander);
            Assert.Equal(expander.Padding, toggle.Padding);

            var source = new Border();
            expander.SetBinding(
                Control.PaddingProperty,
                new Binding(nameof(Border.Padding)) { Source = source }
            );
            foreach (int padding in new[] { 15, 16, 17 })
            {
                source.Padding = new Thickness(padding);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.Equal(source.Padding, toggle.Padding);
            }
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Header_FillsMinimumHeightAndGrowsWithCustomTemplate(bool card) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Height = 240;
            Expander expander = card ? new CardExpander() : new Expander();
            expander.Header = "Details";
            window.Content = expander;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var header = (Border)expander.Template.FindName("ToggleButtonBorder", expander);
            ToggleButton toggle = Assert.IsType<ToggleButton>(header.Child);
            Assert.InRange(header.ActualHeight, 47, 49);
            foreach (double y in new[] { 3.0, header.ActualHeight - 3 })
            {
                Visual hit = Assert.IsAssignableFrom<Visual>(header.InputHitTest(new Point(8, y)));
                Assert.True(hit == toggle || toggle.IsAncestorOf(hit));
            }

            var template = new FrameworkElementFactory(typeof(Border));
            template.SetValue(FrameworkElement.HeightProperty, 72.0);
            expander.HeaderTemplate = new DataTemplate { VisualTree = template };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.True(header.ActualHeight >= 72);
            Assert.True(toggle.ActualHeight >= 72);
        });

    [Theory]
    [InlineData(ExpandDirection.Down)]
    [InlineData(ExpandDirection.Up)]
    [InlineData(ExpandDirection.Left)]
    [InlineData(ExpandDirection.Right)]
    public Task Header_HitsPaddingAndPlacesContentInRequestedDirection(ExpandDirection direction) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Height = 240;
            Motion.SetIsEnabled(window, false);
            var expander = new Expander
            {
                Header = "Details",
                Content = new Border { Width = 80, Height = 48 },
                ExpandDirection = direction,
                IsExpanded = true,
            };
            window.Content = expander;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var header = (Border)expander.Template.FindName("ToggleButtonBorder", expander);
            ToggleButton toggle = Assert.IsType<ToggleButton>(header.Child);
            double width = header.ActualWidth;
            double height = header.ActualHeight;
            Point[] points =
            [
                new(4, height / 2),
                new(width - 4, height / 2),
                new(width / 2, 4),
                new(width / 2, height - 4),
            ];
            foreach (Point point in points)
            {
                Visual hit = Assert.IsAssignableFrom<Visual>(header.InputHitTest(point));
                Assert.True(hit == toggle || toggle.IsAncestorOf(hit));
            }

            Border body = GetBody(expander);
            Rect a = header.TransformToAncestor(expander).TransformBounds(new Rect(header.RenderSize));
            Rect b = body.TransformToAncestor(expander).TransformBounds(new Rect(body.RenderSize));
            Assert.True(body.IsVisible);
            Assert.True(
                direction switch
                {
                    ExpandDirection.Down => b.Top >= a.Bottom - 1,
                    ExpandDirection.Up => b.Bottom <= a.Top + 1,
                    ExpandDirection.Left => b.Right <= a.Left + 1,
                    ExpandDirection.Right => b.Left >= a.Right - 1,
                    _ => false,
                }
            );
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task HeaderFocus_IsReportedByExpanderPeer(bool card) =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            Expander expander = card ? new CardExpander() : new Expander();
            expander.Header = "Settings";
            window.Content = expander;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var header = (Border)expander.Template.FindName("ToggleButtonBorder", expander);
            ToggleButton toggle = Assert.IsType<ToggleButton>(header.Child);
            AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(expander);

            Assert.True(toggle.Focus());
            Assert.True(peer.HasKeyboardFocus());
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task Collapse_HidesBodyOnce_WhenMotionIsRestored(bool card, bool waitForFrame)
    {
        return ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            (Expander expander, Border body) = await ShowExpandedAsync(window, card);
            Assert.True(body.IsVisible);

            List<bool> changes = [];
            var hidden = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            body.IsVisibleChanged += (_, args) =>
            {
                changes.Add((bool)args.NewValue);
                if (!body.IsVisible)
                {
                    hidden.TrySetResult();
                }
            };
            Motion.SetIsEnabled(window, true);
            if (waitForFrame)
            {
                await ControlTestWindow.NextFrameAsync();
            }

            Assert.True(body.RenderTransform.Value.IsIdentity);

            expander.IsExpanded = false;
            Assert.True(body.IsVisible);
            await hidden.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await ControlTestWindow.NextFrameAsync();
            Assert.Equal([false], changes);
            Assert.Equal(Visibility.Collapsed, body.Visibility);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ApplyTemplate_HonorsBorderStyleScope_WhenResourcesChange(bool card)
    {
        return ControlTestWindow.RunAsync(async window =>
        {
            static Style WithPadding(int padding)
            {
                return new Style(typeof(Border))
                {
                    Setters = { new Setter(Border.PaddingProperty, new Thickness(padding)) },
                };
            }

            window.Resources[typeof(Border)] = WithPadding(3);
            Expander expander = card ? new CardExpander() : new Expander();
            expander.Resources[typeof(Border)] = WithPadding(7);
            expander.IsExpanded = true;
            window.Content = expander;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Border body = GetBody(expander);
            Assert.Equal(new Thickness(7), body.Padding);

            expander.Resources[typeof(Border)] = WithPadding(11);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(new Thickness(11), body.Padding);

            expander.Resources.Remove(typeof(Border));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(default(Thickness), body.Padding);
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task Reopen_KeepsBodyVisibleUntilDetach_WhenClosing(bool card, bool midSlide)
    {
        return ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, true);
            (Expander expander, Border body) = await ShowExpandedAsync(window, card);

            int hidden = 0;
            body.IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is false)
                {
                    hidden++;
                }
            };
            expander.IsExpanded = false;
            if (midSlide)
            {
                SeekToMidSlide(body);
                double distance = Math.Abs(body.RenderTransform.Value.OffsetY);
                Assert.True(distance > 0 && distance < body.ActualHeight);
            }

            double offset = body.RenderTransform.Value.OffsetY;
            expander.IsExpanded = true;
            Assert.Equal(offset, body.RenderTransform.Value.OffsetY, 4);
            await ControlTestWindow.NextFrameAsync();
            while (body.HasAnimatedProperties && !body.RenderTransform.Value.IsIdentity)
            {
                await ControlTestWindow.NextFrameAsync();
            }

            Assert.Equal(0, hidden);
            Assert.True(body.IsVisible);
            Assert.True(body.RenderTransform.Value.IsIdentity);
            Assert.False(body.HasAnimatedProperties);

            expander.IsExpanded = false;
            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(body.IsLoaded);
            Assert.False(body.HasAnimatedProperties);
            Assert.Equal(Visibility.Collapsed, body.Visibility);

            window.Content = expander;
            expander.IsExpanded = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Border attached = GetBody(expander);
            Assert.True(attached.IsVisible);
            Assert.True(attached.RenderTransform.Value.IsIdentity);
            Assert.False(attached.HasAnimatedProperties);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DisableDuringTransition_SettlesChevronAndBodyWithoutReplay(bool card) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Height = 220;
            Expander expander = card ? new CardExpander() : new Expander();
            expander.Header = "Options";
            expander.Content = new Border { Height = 48 };
            window.Content = expander;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var header = (Border)expander.Template.FindName("ToggleButtonBorder", expander);
            ToggleButton toggle = Assert.IsType<ToggleButton>(header.Child);
            var chevron = (Grid)toggle.Template.FindName("ChevronGrid", toggle);
            Border body = GetBody(expander);

            foreach (bool expanded in new[] { true, false })
            {
                expander.IsExpanded = expanded;
                await ControlTestWindow.NextFrameAsync();
                Motion.SetIsEnabled(window, false);
                await ControlTestWindow.NextFrameAsync();
                AssertSettled();
                Motion.SetIsEnabled(window, true);
                await ControlTestWindow.NextFrameAsync();
                AssertSettled();
            }

            void AssertSettled()
            {
                Assert.Equal(expander.IsExpanded, body.IsVisible);
                Assert.False(body.HasAnimatedProperties);
                if (expander.IsExpanded)
                {
                    Assert.True(body.RenderTransform.Value.IsIdentity);
                }
                else
                {
                    Assert.Equal(Visibility.Collapsed, body.Visibility);
                }

                RotateTransform rotation = Assert.IsType<RotateTransform>(chevron.RenderTransform);
                Assert.Equal(expander.IsExpanded ? 180 : 0, rotation.Angle);
                Assert.False(rotation.HasAnimatedProperties);
            }
        });

    [Fact]
    public Task CardExpander_HeaderToggleTracksTheAutomationName() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var expander = new CardExpander
            {
                Header = new Grid { Children = { new TextBlock { Text = "Tasks" } } },
            };
            AutomationProperties.SetName(expander, "Startup tasks");
            window.Content = expander;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var toggle = (ToggleButton)expander.Template.FindName("HeaderSite", expander);
            AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(toggle);
            Assert.Equal("Startup tasks", peer.GetName());

            expander.IsExpanded = true;
            AutomationProperties.SetName(expander, "Scheduled tasks");
            Assert.True(toggle.IsChecked);
            Assert.Equal("Scheduled tasks", peer.GetName());
        });

    [Fact]
    public Task CardExpander_FiniteGridConstrainsInnerViewportBelowWrappedHeader() =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Height = 260;
            Motion.SetIsEnabled(window, false);
            var viewer = new ScrollViewer { Content = new Border { Height = 500 } };
            var expander = new CardExpander
            {
                Header = new TextBlock
                {
                    Text = "A long header that wraps onto another line",
                    TextWrapping = TextWrapping.Wrap,
                },
                Content = viewer,
                IsExpanded = true,
            };
            window.Content = new Grid { Height = 170, Children = { expander } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.InRange(viewer.ViewportHeight, 1, 169);
            Assert.True(viewer.ScrollableHeight > 0);
            viewer.ScrollToBottom();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(viewer.ScrollableHeight, viewer.VerticalOffset);
        });

    private static void SeekToMidSlide(Border body)
    {
        LocalValueEnumerator values = body.GetLocalValueEnumerator();
        while (values.MoveNext())
        {
            if (values.Current.Value is AnimationClock { Controller: { } controller } clock)
            {
                controller.SeekAlignedToLastTick(
                    clock.Timeline.Duration.TimeSpan / 2,
                    TimeSeekOrigin.BeginTime
                );
                return;
            }
        }

        Assert.Fail("Expected a running slide on the expander body.");
    }

    private static async Task<(Expander Expander, Border Body)> ShowExpandedAsync(Window window, bool card)
    {
        Expander expander = card ? new CardExpander() : new Expander();
        expander.Header = "Options";
        expander.Content = new Border { Height = 48 };
        expander.IsExpanded = true;
        window.Content = expander;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        return (expander, GetBody(expander));
    }

    private static Border GetBody(Expander expander)
    {
        return (Border)expander.Template.FindName("ContentPresenterBorder", expander);
    }
}
