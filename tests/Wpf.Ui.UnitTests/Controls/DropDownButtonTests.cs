// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DropDownButton = Wpf.Ui.Controls.DropDownButton;

namespace Wpf.Ui.UnitTests.Controls;

public class DropDownButtonTests
{
    [Fact]
    public Task ClearingOrReplacingFlyout_DetachesThePreviousMenu() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var menu = new ContextMenu { Items = { "Refresh" } };
            var button = new DropDownButton { Flyout = menu };
            window.Content = button;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            button.Flyout = null;
            Release(button);
            Assert.False(menu.IsOpen);

            button.Flyout = menu;
            Release(button);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(button.IsDropDownOpen);
            var replacement = new ContextMenu { Items = { "Details" } };
            button.Flyout = replacement;
            Assert.False(menu.IsOpen);
            Assert.False(button.IsDropDownOpen);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            menu.PlacementTarget = window;
            menu.IsOpen = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(button.IsDropDownOpen);
            menu.IsOpen = false;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Release(button);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(replacement.IsOpen);
            Assert.True(button.IsDropDownOpen);
            replacement.IsOpen = false;
        });

    [Fact]
    public Task ReplacingFlyout_CloseCallbackCanClearTheReplacement() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var menu = new ContextMenu { Items = { "Refresh" } };
            var replacement = new ContextMenu { Items = { "Details" } };
            var button = new DropDownButton { Flyout = menu };
            window.Content = button;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Release(button);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(menu.IsOpen);

            var descriptor = DependencyPropertyDescriptor.FromProperty(
                ContextMenu.IsOpenProperty,
                typeof(ContextMenu)
            );
            EventHandler clear = (_, _) => button.Flyout = null;
            descriptor.AddValueChanged(menu, clear);
            try
            {
                button.Flyout = replacement;
            }
            finally
            {
                descriptor.RemoveValueChanged(menu, clear);
            }

            Assert.Null(button.Flyout);
            Release(button);
            Assert.False(replacement.IsOpen);
            Assert.False(button.IsDropDownOpen);
        });

    [Fact]
    public Task SharedFlyout_OnlyFollowsItsOwnerAcrossUnloadAndReload() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var menu = new ContextMenu { Items = { "Refresh" } };
            var first = new DropDownButton { Flyout = menu };
            var second = new DropDownButton { Flyout = menu };
            var panel = new StackPanel { Children = { first, second } };
            window.Content = panel;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Release(first);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(first.IsDropDownOpen);
            Assert.False(second.IsDropDownOpen);
            Release(second);
            Assert.Same(first, menu.PlacementTarget);
            panel.Children.Remove(second);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(menu.IsOpen);

            panel.Children.Remove(first);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(menu.IsOpen);
            Assert.NotSame(first, menu.PlacementTarget);
            Assert.False(first.IsDropDownOpen);

            _ = panel.Children.Add(second);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Release(second);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(second, menu.PlacementTarget);
            Assert.True(second.IsDropDownOpen);
            Assert.False(first.IsDropDownOpen);
            menu.IsOpen = false;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(second.IsDropDownOpen);
        });

    private static void Release(DropDownButton button) =>
        button.RaiseEvent(
            new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            {
                RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent,
            }
        );
}
