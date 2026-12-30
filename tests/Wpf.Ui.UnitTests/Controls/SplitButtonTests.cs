// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Reflection;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using SplitButton = Wpf.Ui.Controls.SplitButton;

namespace Wpf.Ui.UnitTests.Controls;

public class SplitButtonTests
{
    [Fact]
    public Task ReplacingFlyout_ClosesOnlyTheOwnedMenuAndIgnoresItsLaterEvents() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var menu = new ContextMenu { Items = { new MenuItem { Header = "Refresh" } } };
            var button = new SplitButton { Flyout = menu };
            var other = new Button();
            window.Content = new StackPanel { Children = { button, other } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            menu.PlacementTarget = button;
            menu.IsOpen = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(button.IsDropDownOpen);
            button.Flyout = new ContextMenu();
            Assert.False(menu.IsOpen);
            Assert.False(button.IsDropDownOpen);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            menu.PlacementTarget = other;
            menu.IsOpen = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(button.IsDropDownOpen);
            button.Flyout = menu;
            button.Flyout = null;
            Assert.True(menu.IsOpen);
            Assert.Same(other, menu.PlacementTarget);
            menu.IsOpen = false;
        });

    [Fact]
    public Task SharedMenu_ChangingTargetBeforeCloseClearsTheOldButton() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var menu = new ContextMenu { Items = { new MenuItem { Header = "Refresh" } } };
            var first = new SplitButton { Flyout = menu };
            var second = new SplitButton { Flyout = menu };
            window.Content = new StackPanel { Children = { first, second } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            menu.PlacementTarget = first;
            menu.IsOpen = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(first.IsDropDownOpen);
            Assert.False(second.IsDropDownOpen);
            menu.PlacementTarget = second;
            menu.IsOpen = false;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(first.IsDropDownOpen);
            menu.IsOpen = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(first.IsDropDownOpen);
            Assert.True(second.IsDropDownOpen);
            menu.IsOpen = false;
        });

    [Fact]
    public Task ReloadAndRetemplate_KeepOnlyTheCurrentPartsAndOneMenuSubscription() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var menu = new ContextMenu { Items = { new MenuItem { Header = "Refresh" } } };
            var button = new TestSplitButton
            {
                Style = (Style)window.FindResource("DefaultUiSplitButtonStyle"),
                Flyout = menu,
            };
            window.Content = button;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ControlTemplate original = button.Template;
            ToggleButton toggle = Assert.IsType<ToggleButton>(button.Toggle);
            button.Template = new ControlTemplate(typeof(SplitButton))
            {
                VisualTree = new FrameworkElementFactory(typeof(Border)),
            };
            button.ApplyTemplate();
            Assert.Null(button.Toggle);
            button.Template = original;
            button.ApplyTemplate();
            Assert.NotNull(button.Toggle);
            Assert.NotSame(toggle, button.Toggle);

            button.Flyout = null;
            button.Flyout = menu;
            menu.PlacementTarget = button;
            menu.IsOpen = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(1, button.Openings);
            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(menu.IsOpen);
            Assert.False(button.IsDropDownOpen);

            window.Content = button;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            menu.IsOpen = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(button.IsDropDownOpen);
            Assert.Equal(2, button.Openings);
            menu.IsOpen = false;
        });

    [Fact]
    public Task AltDown_OpensTheMenuAndEscapeReturnsFocusWithoutInvokingThePrimaryCommand() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            ICommand command = Substitute.For<ICommand>();
            command.CanExecute(null).Returns(true);
            var menu = new ContextMenu { Items = { new MenuItem { Header = "Refresh" } } };
            var button = new SplitButton
            {
                Content = "Clean",
                Command = command,
                Flyout = menu,
            };
            menu.SetBinding(ContextMenu.PlacementTargetProperty, new Binding { Source = window });
            window.Tag = false;
            button.SetBinding(
                SplitButton.IsDropDownOpenProperty,
                new Binding(nameof(window.Tag)) { Source = window, Mode = BindingMode.TwoWay }
            );
            window.Content = button;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(button.Focus());
            Press(button, Key.Down);
            Assert.False(menu.IsOpen);
            Assert.Same(button, Keyboard.FocusedElement);
            Assert.True(Press(button, Key.Down, alt: true));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(menu.IsOpen);
            Assert.Same(button, menu.PlacementTarget);
            Assert.Equal(true, window.Tag);
            if (button.IsKeyboardFocused)
            {
                Assert.True(Press(button, Key.Enter));
                Assert.True(Press(button, Key.Space));
                Assert.True(menu.IsOpen);
            }
            else
            {
                Assert.True(menu.IsKeyboardFocusWithin);
            }

            Press(Assert.IsAssignableFrom<UIElement>(Keyboard.FocusedElement), Key.Escape);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(menu.IsOpen);
            Assert.Equal(false, window.Tag);
            Assert.Same(button, Keyboard.FocusedElement);
            command.DidNotReceive().Execute(null);
            Press(button, Key.Enter);
            command.Received(1).Execute(null);

            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(window, menu.PlacementTarget);
            Assert.True(BindingOperations.IsDataBound(menu, ContextMenu.PlacementTargetProperty));
        });

    private static bool Press(UIElement target, Key key, bool alt = false)
    {
        var e = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(target),
            Environment.TickCount,
            key
        )
        {
            RoutedEvent = Keyboard.KeyDownEvent,
        };
        if (alt)
        {
            // WPF marks Alt combinations as system keys before routing KeyDown.
            typeof(KeyEventArgs)
                .GetMethod("MarkSystem", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(e, null);
        }

        target.RaiseEvent(e);
        return e.Handled;
    }

    private sealed class TestSplitButton : SplitButton
    {
        public ToggleButton? Toggle => SplitButtonToggleButton;

        public int Openings { get; private set; }

        protected override void OnContextMenuOpened(object sender, RoutedEventArgs e)
        {
            Openings++;
            base.OnContextMenuOpened(sender, e);
        }
    }
}
