// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using CardExpander = Wpf.Ui.Controls.CardExpander;
using Motion = Wpf.Ui.Controls.Motion;

namespace Wpf.Ui.UnitTests.Controls;

public class ExpanderTests
{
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

            var body = (Border)expander.Template.FindName("ContentPresenterBorder", expander);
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
            var body = (Border)expander.Template.FindName("ContentPresenterBorder", expander);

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
}
