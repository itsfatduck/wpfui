// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class NavigationItemStateTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task FirstMeasure_UsesThePaneStateBeforeLoaded(bool open) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var item = new NavigationViewItem("Home", SymbolRegular.Home24, typeof(Page))
            {
                IsPaneOpen = !open,
            };
            var footer = new NavigationViewItem { Content = "Settings", IsPaneOpen = !open };
            var view = new NavigationView
            {
                Style = (Style)window.FindResource("DefaultNavigationViewStyle"),
                IsPaneOpen = open,
                MenuItems = { item },
                FooterMenuItems = { footer },
            };

            view.Measure(new Size(900, 600));
            Assert.NotNull(VisualTreeHelper.GetParent(item));
            Assert.NotNull(VisualTreeHelper.GetParent(footer));
            Assert.False(item.IsLoaded);
            Assert.Equal(open, item.IsPaneOpen);
            Assert.Equal(open, footer.IsPaneOpen);

            view.IsPaneOpen = !open;
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(!open, item.IsPaneOpen);
            Assert.Equal(!open, footer.IsPaneOpen);

            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            view.IsPaneOpen = open;
            Assert.Equal(!open, item.IsPaneOpen);
            Assert.Equal(!open, footer.IsPaneOpen);
        });

    [Fact]
    public Task MeasuringDetachedMenu_DoesNotWriteToAPaneBinding() =>
        ControlTestWindow.RunAsync(window =>
        {
            var source = new NavigationViewItem { IsPaneOpen = false };
            var item = new NavigationViewItem { Content = "Home" };
            item.SetBinding(
                NavigationViewItem.IsPaneOpenProperty,
                new Binding(nameof(source.IsPaneOpen)) { Source = source, Mode = BindingMode.TwoWay }
            );
            var view = new NavigationView
            {
                Style = (Style)window.FindResource("DefaultNavigationViewStyle"),
                IsPaneOpen = true,
                MenuItems = { item },
            };

            view.Measure(new Size(900, 600));
            Assert.NotNull(VisualTreeHelper.GetParent(item));

            Assert.True(BindingOperations.IsDataBound(item, NavigationViewItem.IsPaneOpenProperty));
            Assert.False(source.IsPaneOpen);
            Assert.False(item.IsPaneOpen);
            return Task.CompletedTask;
        });

    [Fact]
    public Task CompactLeft_UsesOnlyTheCurrentTextAndPreservesACallerToolTip() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var item = new NavigationViewItem("Home", SymbolRegular.Home24, typeof(Page));
            var view = new NavigationView { IsPaneOpen = false, MenuItems = { item } };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal("Home", item.ToolTip);
            ContentPresenter labelHost = Assert.IsType<ContentPresenter>(
                item.Template.FindName("ElementContentPresenter", item)
            );
            Assert.False(labelHost.IsVisible);
            item.Content = "Trang chủ";
            Assert.Equal("Trang chủ", item.ToolTip);

            view.IsPaneOpen = true;
            Assert.Null(item.ToolTip);
            Assert.True(labelHost.IsVisible);
            view.IsPaneOpen = false;
            item.Icon = null;
            Assert.Null(item.ToolTip);
            Assert.True(labelHost.IsVisible);
            item.Icon = new SymbolIcon(SymbolRegular.Home24);
            Assert.Equal("Trang chủ", item.ToolTip);

            var label = new System.Windows.Controls.TextBlock { Text = "Custom" };
            item.Content = label;
            Assert.Null(item.ToolTip);
            Assert.Same(label, item.Content);

            item.Content = "Home";
            item.SetBinding(
                FrameworkElement.ToolTipProperty,
                new Binding(nameof(item.Tag)) { Source = item }
            );
            Assert.Null(item.ToolTip);
            item.Tag = "My hint";
            view.IsPaneOpen = true;
            view.IsPaneOpen = false;
            Assert.Equal("My hint", item.ToolTip);
            Assert.True(BindingOperations.IsDataBound(item, FrameworkElement.ToolTipProperty));

            item.ClearValue(FrameworkElement.ToolTipProperty);
            Assert.Equal("Home", item.ToolTip);
            item.Tag = null;
            item.SetBinding(
                FrameworkElement.ToolTipProperty,
                new Binding(nameof(item.Tag)) { Source = item }
            );
            Assert.Null(item.ToolTip);
            BindingOperations.ClearBinding(item, FrameworkElement.ToolTipProperty);
            Assert.Equal("Home", item.ToolTip);

            view.PaneDisplayMode = NavigationViewPaneDisplayMode.Top;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Null(item.ToolTip);
            view.MenuItems.Remove(item);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            window.Content = new NavigationView { IsPaneOpen = false, MenuItems = { item } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal("Home", item.ToolTip);
        });

    [Fact]
    public Task SelectionAfterIdle_StartsAtTheFirstFrame() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var item = new NavigationViewItem { Content = "Home" };
            var view = new NavigationView { MenuItems = { item } };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            System.Windows.Shapes.Rectangle indicator = Assert.IsType<System.Windows.Shapes.Rectangle>(
                item.Template.FindName("PART_SelectionIndicator", item)
            );

            await Task.Delay(300, TestContext.Current.CancellationToken);
            double? firstFrame = null;
            void Capture(object? sender, EventArgs args) => firstFrame ??= indicator.Opacity;

            item.Activate(view);
            Assert.Equal(0, indicator.Opacity);
            CompositionTarget.Rendering += Capture;
            try
            {
                await ControlTestWindow.NextFrameAsync();
                Assert.Equal(0d, firstFrame);
            }
            finally
            {
                CompositionTarget.Rendering -= Capture;
            }

            Motion.SetIsEnabled(view, false);
            Assert.Equal(1, indicator.Opacity);
        });

    [Theory]
    [InlineData(NavigationViewPaneDisplayMode.LeftMinimal)]
    [InlineData(NavigationViewPaneDisplayMode.LeftFluent)]
    public Task PressedAndDisabled_UseTheThemeBrushForLabelAndIcon(NavigationViewPaneDisplayMode mode) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var symbol = new SymbolIcon(SymbolRegular.Home24);
            var item = new PressableItem
            {
                Style = (Style)window.FindResource("NavigationViewItemDefaultStyle"),
                Content = "Home",
                Icon = symbol,
            };
            var view = new NavigationView { PaneDisplayMode = mode, MenuItems = { item } };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ContentPresenter label = Assert.IsType<ContentPresenter>(
                item.Template.FindName("ElementContentPresenter", item)
            );
            FrameworkElement icon = Assert.IsAssignableFrom<FrameworkElement>(
                item.Template.FindName("IconContentPresenter", item)
            );
            Border border = Assert.IsType<Border>(item.Template.FindName("MainBorder", item));

            item.Press(true);
            Check("NavigationViewItemForegroundPressed", "NavigationViewItemBackgroundPressed");
            item.Press(false);
            item.Activate(view);
            item.IsEnabled = false;
            Check("TextFillColorDisabledBrush", "NavigationViewItemBackground");

            void Check(string resource, string background)
            {
                object expected = item.FindResource(resource);
                Assert.Same(expected, item.Foreground);
                Assert.Same(expected, TextElement.GetForeground(label));
                Assert.Same(expected, TextElement.GetForeground(icon));
                Assert.Same(expected, symbol.Foreground);
                Assert.Same(item.FindResource(background), border.Background);
            }
        });

    [Theory]
    [InlineData(NavigationViewPaneDisplayMode.Left)]
    [InlineData(NavigationViewPaneDisplayMode.Top)]
    public Task SubMenu_OpensImmediatelyWithoutMotionAndStopsWhenInterrupted(
        NavigationViewPaneDisplayMode mode
    ) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var group = new NavigationViewItem
            {
                Content = "Tools",
                MenuItems = { new NavigationViewItem("Page", typeof(Page)) },
            };
            var view = new NavigationView { PaneDisplayMode = mode, MenuItems = { group } };
            Motion.SetIsEnabled(view, false);
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            NavigationViewItemsControl list = Assert.IsType<NavigationViewItemsControl>(
                group.Template.FindName("PART_SubMenuItems", group)
            );
            group.IsExpanded = true;
            AssertExpanded();

            Motion.SetIsEnabled(view, true);
            AssertExpanded();
            group.IsExpanded = false;
            group.IsExpanded = true;
            Assert.True(list.HasAnimatedProperties);
            Motion.SetIsEnabled(view, false);
            AssertExpanded();
            Motion.SetIsEnabled(view, true);
            group.IsExpanded = false;
            group.IsExpanded = true;
            Assert.True(list.HasAnimatedProperties);
            var chevron = group.Template.FindName("PART_ExpandChevron", group) as SymbolIcon;
            var rotation = chevron?.RenderTransform as RotateTransform;
            group.Template = null;
            Assert.False(list.HasAnimatedProperties);
            if (rotation is not null)
            {
                Assert.False(rotation.HasAnimatedProperties);
            }

            void AssertExpanded()
            {
                Assert.True(group.IsExpanded);
                Assert.Equal(1, list.Opacity);
                Assert.False(list.HasAnimatedProperties);
                if (mode == NavigationViewPaneDisplayMode.Left)
                {
                    SymbolIcon arrow = Assert.IsType<SymbolIcon>(
                        group.Template.FindName("PART_ExpandChevron", group)
                    );
                    RotateTransform angle = Assert.IsType<RotateTransform>(arrow.RenderTransform);
                    Assert.Equal(-180, angle.Angle);
                    Assert.False(angle.HasAnimatedProperties);
                }
            }
        });

    [Fact]
    public Task SwitchFromCompactLeftToTop_GroupClickOpensAndClosesPopup() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var group = new PressableItem
            {
                Style = (Style)window.FindResource("NavigationViewItemDefaultStyle"),
                Content = "Tools",
                MenuItems = { new NavigationViewItem("Page", typeof(Page)) },
            };
            var view = new NavigationView { IsPaneOpen = false, MenuItems = { group } };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            view.PaneDisplayMode = NavigationViewPaneDisplayMode.Top;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Popup popup = Assert.IsType<Popup>(group.Template.FindName("SubMenuPopup", group));
            group.ClickHeader();
            Assert.True(group.IsExpanded);
            Assert.True(popup.IsOpen);
            group.ClickHeader();
            Assert.False(popup.IsOpen);
        });

    private sealed class PressableItem : NavigationViewItem
    {
        public void Press(bool value) => IsPressed = value;

        public void ClickHeader() => OnClick();
    }
}
