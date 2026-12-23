// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class NavigationViewAutomationTests
{
    [Fact]
    public Task Select_CanceledNavigationKeepsTheCurrentPageInTheSelectionContainer() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var home = new NavigationViewItem("Home", typeof(Page));
            var settings = new NavigationViewItem("Settings", typeof(UserControl));
            AutomationProperties.SetAutomationId(home, "Home");
            AutomationProperties.SetAutomationId(settings, "Settings");
            var view = new NavigationView { MenuItems = { home }, FooterMenuItems = { settings } };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            ISelectionItemProvider first = SelectionItem(home);
            ISelectionItemProvider second = SelectionItem(settings);
            first.Select();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(home, view.SelectedItem);

            int attempts = 0;
            view.Navigating += (_, args) =>
            {
                attempts++;
                args.Cancel = true;
            };
            second.Select();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(1, attempts);
            Assert.Same(home, view.SelectedItem);
            Assert.True(first.IsSelected);
            Assert.False(second.IsSelected);
            Assert.Throws<InvalidOperationException>(second.AddToSelection);
            Assert.Throws<InvalidOperationException>(first.RemoveFromSelection);
            Assert.Same(home, view.SelectedItem);

            IntPtr handle = new WindowInteropHelper(window).Handle;
            await Task.Run(() =>
            {
                AutomationElement footer = AutomationElement
                    .FromHandle(handle)
                    .FindFirst(
                        TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.AutomationIdProperty, "Settings")
                    );
                SelectionItemPattern item = Assert.IsType<SelectionItemPattern>(
                    footer.GetCurrentPattern(SelectionItemPattern.Pattern)
                );
                SelectionPattern container = Assert.IsType<SelectionPattern>(
                    item.Current.SelectionContainer.GetCurrentPattern(SelectionPattern.Pattern)
                );
                Assert.False(container.Current.CanSelectMultiple);
                Assert.True(container.Current.IsSelectionRequired);
                Assert.Equal("Home", Assert.Single(container.Current.GetSelection()).Current.AutomationId);
            });
        });

    [Fact]
    public Task Expand_GroupOnlyExposesExpansionAndLeavesTheCurrentPageSelected() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var group = new NavigationViewItem
            {
                Content = "More",
                MenuItems = { new NavigationViewItem("Reports", typeof(UserControl)) },
            };
            var home = new NavigationViewItem("Home", typeof(Page));
            var view = new NavigationView { MenuItems = { group }, FooterMenuItems = { home } };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            SelectionItem(home).Select();

            AutomationPeer peer = MenuItemPeer(group);
            Assert.Null(peer.GetPattern(PatternInterface.Invoke));
            Assert.Null(peer.GetPattern(PatternInterface.SelectionItem));
            IExpandCollapseProvider provider = Assert.IsAssignableFrom<IExpandCollapseProvider>(
                peer.GetPattern(PatternInterface.ExpandCollapse)
            );
            provider.Expand();
            provider.Expand();
            Assert.True(group.IsExpanded);
            provider.Collapse();
            Assert.False(group.IsExpanded);
            Assert.Same(home, view.SelectedItem);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Invoke_CommandOnlyItemRunsOnceUnlessRemovedBeforeDispatch(bool remove) =>
        ControlTestWindow.RunAsync(async window =>
        {
            ICommand command = Substitute.For<ICommand>();
            command.CanExecute("sample").Returns(true);
            var item = new NavigationViewItem
            {
                Content = "Run",
                Command = command,
                CommandParameter = "sample",
            };
            var home = new NavigationViewItem("Home", typeof(Page));
            var view = new NavigationView { MenuItems = { home }, FooterMenuItems = { item } };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            SelectionItem(home).Select();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            AutomationPeer peer = MenuItemPeer(item);
            Assert.Null(peer.GetPattern(PatternInterface.SelectionItem));
            IInvokeProvider invoke = Assert.IsAssignableFrom<IInvokeProvider>(
                peer.GetPattern(PatternInterface.Invoke)
            );
            item.IsEnabled = false;
            Assert.Throws<ElementNotEnabledException>(invoke.Invoke);
            item.IsEnabled = true;
            invoke.Invoke();
            if (remove)
            {
                view.FooterMenuItems.Remove(item);
            }

            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            command.Received(remove ? 0 : 1).Execute("sample");
            Assert.Same(home, view.SelectedItem);
        });

    [Fact]
    public Task Invoke_RetargetingARoutedCommandBeforeDispatchCancelsTheInvocation() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var command = new RoutedCommand();
            var original = new Border();
            var replacement = new Border();
            int calls = 0;
            original.CommandBindings.Add(new CommandBinding(command, (_, _) => calls++));
            replacement.CommandBindings.Add(new CommandBinding(command, (_, _) => calls++));
            var item = new NavigationViewItem { Command = command, CommandTarget = original };
            var view = new NavigationView { MenuItems = { item } };
            window.Content = new Grid { Children = { original, replacement, view } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            IInvokeProvider invoke = Assert.IsAssignableFrom<IInvokeProvider>(
                MenuItemPeer(item).GetPattern(PatternInterface.Invoke)
            );
            invoke.Invoke();
            item.CommandTarget = replacement;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0, calls);

            invoke.Invoke();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(1, calls);
        });

    private static ISelectionItemProvider SelectionItem(NavigationViewItem item) =>
        Assert.IsAssignableFrom<ISelectionItemProvider>(
            MenuItemPeer(item).GetPattern(PatternInterface.SelectionItem)
        );

    private static AutomationPeer MenuItemPeer(NavigationViewItem item)
    {
        ItemsControl menu = ItemsControl.ItemsControlFromItemContainer(item);
        return Assert.Single(UIElementAutomationPeer.CreatePeerForElement(menu).GetChildren());
    }
}
