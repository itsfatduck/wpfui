// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using NavigationFrame = Wpf.Ui.Controls.NavigationViewContentPresenter;

namespace Wpf.Ui.UnitTests.Controls;

public class NavigationLayoutTests
{
    [Fact]
    public Task EndInit_LeavesPendingLayoutToTheDispatcher() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var host = new Grid();
            window.Content = host;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var view = new NavigationView();
            view.BeginInit();
            _ = host.Children.Add(view);
            Assert.False(host.IsMeasureValid);
            view.EndInit();

            Assert.False(host.IsMeasureValid);
            var page = new Page();
            Assert.True(view.ReplaceContent(page));
            Assert.False(host.IsMeasureValid);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            NavigationFrame frame = Assert.IsType<NavigationFrame>(
                view.Template.FindName("PART_NavigationViewContentPresenter", view)
            );
            Assert.Same(page, frame.Content);
            Assert.True(view.IsArrangeValid);
            Assert.True(view.ActualWidth > 0);
        });

    [Fact]
    public Task LeaveFluentMode_RestoresBackAndTogglePreferences() =>
        ControlTestWindow.RunAsync(_ =>
        {
            var view = new NavigationView
            {
                IsBackButtonVisible = NavigationViewBackButtonVisible.Visible,
                IsPaneToggleVisible = true,
            };
            view.PaneDisplayMode = NavigationViewPaneDisplayMode.LeftFluent;
            Assert.Equal(NavigationViewBackButtonVisible.Collapsed, view.IsBackButtonVisible);
            Assert.False(view.IsPaneToggleVisible);

            view.PaneDisplayMode = NavigationViewPaneDisplayMode.Left;
            Assert.Equal(NavigationViewBackButtonVisible.Visible, view.IsBackButtonVisible);
            Assert.True(view.IsPaneToggleVisible);

            view.IsPaneToggleVisible = false;
            view.PaneDisplayMode = NavigationViewPaneDisplayMode.LeftFluent;
            view.PaneDisplayMode = NavigationViewPaneDisplayMode.Top;
            Assert.False(view.IsPaneToggleVisible);
            return Task.CompletedTask;
        });

    [Fact]
    public Task Pane_AdoptsCurrentLengthsWhenMotionIsDisabledOrInterrupted() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var view = new NavigationView { OpenPaneLength = 170, CompactPaneLength = 56 };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Grid pane = Assert.IsAssignableFrom<Grid>(view.Template.FindName("PaneGrid", view));
            Assert.False(pane.HasAnimatedProperties);
            Assert.Equal(170, pane.Width);
            view.IsPaneOpen = false;
            Assert.Equal(56, pane.Width);
            view.CompactPaneLength = 48;
            Assert.Equal(48, pane.Width);

            Motion.SetIsEnabled(window, true);
            Assert.False(pane.HasAnimatedProperties);
            view.IsPaneOpen = true;
            Assert.True(pane.HasAnimatedProperties);
            view.IsPaneOpen = false;
            Motion.SetIsEnabled(window, false);
            Assert.Equal(48, pane.Width);
            Assert.False(pane.HasAnimatedProperties);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CompactPane_KeepsTheActiveRouteAndClosesOtherGroups(bool footer) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var page = new NavigationViewItem("Page", typeof(Page));
            var group = new NavigationViewItem { Content = "Group", MenuItems = { page } };
            var selected = new NavigationViewItem("Settings", typeof(UserControl));
            var view = new NavigationView { MenuItems = { group }, TransitionDuration = 0 };
            _ = (footer ? view.FooterMenuItems : view.MenuItems).Add(selected);
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.True(view.Navigate(typeof(Page)));
            Assert.True(view.Navigate(typeof(UserControl)));
            group.IsExpanded = true;
            Assert.True(selected.IsActive);
            int changes = 0;
            DependencyPropertyDescriptor descriptor = DependencyPropertyDescriptor.FromProperty(
                NavigationViewItem.IsActiveProperty,
                typeof(NavigationViewItem)
            );
            descriptor.AddValueChanged(selected, OnActiveChanged);
            try
            {
                view.IsPaneOpen = false;
                Assert.False(group.IsExpanded);
                Assert.True(selected.IsActive);
                Assert.Same(selected, view.SelectedItem);
                Assert.Equal(0, changes);
            }
            finally
            {
                descriptor.RemoveValueChanged(selected, OnActiveChanged);
            }

            view.IsPaneOpen = true;
            Assert.True(view.GoBack());
            Assert.True(page.IsActive);
            view.IsPaneOpen = false;
            Assert.False(group.IsExpanded);
            Assert.True(group.IsActive);
            Assert.False(page.IsActive);
            Assert.Same(page, view.SelectedItem);

            void OnActiveChanged(object? sender, EventArgs args) => changes++;
        });

    [Fact]
    public Task FluentItem_SelectionRetainsLabelAndUserBrush() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var item = new NavigationViewItem("Home", SymbolRegular.Home24, typeof(Page));
            var view = new NavigationView
            {
                PaneDisplayMode = NavigationViewPaneDisplayMode.LeftFluent,
                MenuItems = { item },
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Grid label = Assert.IsType<Grid>(item.Template.FindName("ContentGrid", item));
            var height = label.ActualHeight;
            Assert.True(height > 0);

            var brush = new LinearGradientBrush();
            item.BorderBrush = brush;
            item.Activate(view);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(label.HasAnimatedProperties);
            Assert.Equal(height, label.ActualHeight);
            Assert.Equal(1, label.Opacity);
            Assert.Same(brush, item.BorderBrush);
        });

    [Theory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public Task TopMenu_RevealsSelectionAfterNavigationAndResize(FlowDirection flow) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Width = 700;
            window.Height = 260;
            var first = new NavigationViewItem("Home", typeof(Page)) { Width = 140 };
            var last = new NavigationViewItem("Settings", typeof(UserControl)) { Width = 140 };
            ObservableCollection<NavigationViewItem> items =
            [
                first,
                new NavigationViewItem { Width = 180 },
                last,
            ];
            var view = new NavigationView
            {
                PaneDisplayMode = NavigationViewPaneDisplayMode.Top,
                FlowDirection = flow,
                IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
                MenuItemsSource = items,
                TransitionDuration = 0,
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(view.Navigate(typeof(UserControl)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            window.Width = 320;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertVisible(last);
            Assert.True(view.Navigate(typeof(Page)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertVisible(first);
            Assert.True(view.GoBack());
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertVisible(last);

            ItemsControl menu = Assert.IsAssignableFrom<ItemsControl>(
                view.Template.FindName("PART_MenuItemsItemsControl", view)
            );
            System.Windows.Controls.ScrollViewer scroll =
                Assert.IsAssignableFrom<System.Windows.Controls.ScrollViewer>(menu.Parent);
            scroll.ScrollToLeftEnd();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0, scroll.HorizontalOffset);
            Assert.Same(last, view.SelectedItem);

            first.Width = 245;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertVisible(last);

            items.Move(2, 0);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertVisible(last);

            void AssertVisible(NavigationViewItem item)
            {
                Assert.Same(item, view.SelectedItem);
                Rect bounds = item.TransformToAncestor(view).TransformBounds(new Rect(item.RenderSize));
                Assert.InRange(bounds.Left, -1, view.ActualWidth - bounds.Width + 1);
            }
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task DetailPage_PreservesRootSelectionThroughBack(bool listed, bool nested) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var root = new NavigationViewItem("Home", typeof(Page));
            var detail = new NavigationViewItem("Detail", typeof(UserControl));
            var view = new NavigationView { MenuItems = { root }, TransitionDuration = 0 };
            if (nested)
            {
                view.MenuItems.Add(new NavigationViewItem { MenuItems = { detail } });
            }
            else if (listed)
            {
                view.MenuItems.Add(detail);
            }

            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(view.Navigate(typeof(Page)));
            Assert.True(view.NavigateWithHierarchy(typeof(UserControl)));
            Assert.False(detail.IsActive);
            view.IsPaneOpen = false;
            Assert.False(detail.IsActive);
            Assert.Same(root, view.SelectedItem);
            Assert.True(root.IsActive);
            Assert.True(view.GoBack());
            Assert.True(root.IsActive);
            Assert.False(detail.IsActive);
        });

    [Theory]
    [InlineData(NavigationViewPaneDisplayMode.Left)]
    [InlineData(NavigationViewPaneDisplayMode.Top)]
    [InlineData(NavigationViewPaneDisplayMode.Bottom)]
    public Task BackArrow_FollowsLanguageDirectionWithoutRecreatingTheView(NavigationViewPaneDisplayMode mode) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var view = new NavigationView
            {
                PaneDisplayMode = mode,
                IsBackButtonVisible = NavigationViewBackButtonVisible.Visible,
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Wpf.Ui.Controls.Button back = Assert.IsType<Wpf.Ui.Controls.Button>(
                view.Template.FindName("PART_BackButton", view)
            );
            SymbolIcon arrow = Assert.IsType<SymbolIcon>(back.Icon);
            Assert.Equal(SymbolRegular.ArrowLeft48, arrow.Symbol);
            view.FlowDirection = FlowDirection.RightToLeft;
            Assert.Equal(SymbolRegular.ArrowRight48, arrow.Symbol);
            view.FlowDirection = FlowDirection.LeftToRight;
            Assert.Equal(SymbolRegular.ArrowLeft48, arrow.Symbol);
        });

    [Fact]
    public Task TopMenu_ReclaimsSpaceWhenABadgeIsRemoved() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var item = new NavigationViewItem("Tasks", typeof(Page));
            var view = new NavigationView
            {
                PaneDisplayMode = NavigationViewPaneDisplayMode.Top,
                MenuItems = { item },
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ContentPresenter badge = Assert.IsType<ContentPresenter>(item.Template.FindName("PART_InfoBadge", item));
            Assert.Equal(0, badge.DesiredSize.Width);

            item.InfoBadge = new InfoBadge { Width = 24 };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(badge.IsVisible);
            Assert.True(badge.DesiredSize.Width >= 24);

            item.InfoBadge = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0, badge.DesiredSize.Width);
        });

    [Fact]
    public Task ContentPresenter_RespectsTheHostsScrollChoiceAcrossVisits() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var host = new NavigationFrame { TransitionDuration = 0 };
            window.Content = host;
            var page = new Page();
            ScrollViewer.SetCanContentScroll(page, false);
            Assert.True(host.Navigate(page));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(host.IsDynamicScrollViewerEnabled);

            Assert.True(host.Navigate(new Page()));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(host.IsDynamicScrollViewerEnabled);

            var style = new Style(
                typeof(NavigationFrame),
                (Style)window.FindResource("DefaultNavigationViewContentPresenterStyle")
            );
            style.Setters.Add(new Setter(NavigationFrame.IsDynamicScrollViewerEnabledProperty, false));
            host.Style = style;
            Assert.True(host.Navigate(new Page()));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(host.IsDynamicScrollViewerEnabled);
        });

    [Fact]
    public Task TopMenu_HonorsFrameMarginAndPageDirection() =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Height = 320;
            var view = new NavigationView
            {
                PaneDisplayMode = NavigationViewPaneDisplayMode.Top,
                FlowDirection = FlowDirection.RightToLeft,
                FrameMargin = new Thickness(0, 50, 0, 0),
                MenuItems = { new NavigationViewItem("Home", typeof(Page)) },
                TransitionDuration = 0,
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Grid pane = Assert.IsType<Grid>(view.Template.FindName("PaneGrid", view));
            Assert.True(pane.TranslatePoint(default, view).Y >= 49);

            Assert.True(view.Navigate(typeof(Page)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            NavigationFrame frame = Assert.IsType<NavigationFrame>(
                view.Template.FindName("PART_NavigationViewContentPresenter", view)
            );
            ContentPresenter presenter = Assert.IsType<ContentPresenter>(
                frame.Template.FindName("PART_FrameCP", frame)
            );
            Assert.Equal(FlowDirection.RightToLeft, presenter.FlowDirection);
        });
}
