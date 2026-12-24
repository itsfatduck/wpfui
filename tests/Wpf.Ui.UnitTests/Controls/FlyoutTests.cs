// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Flyout = Wpf.Ui.Controls.Flyout;
using Motion = Wpf.Ui.Controls.Motion;
using NumberBox = Wpf.Ui.Controls.NumberBox;
using NumberBoxSpinButtonPlacementMode = Wpf.Ui.Controls.NumberBoxSpinButtonPlacementMode;

namespace Wpf.Ui.UnitTests.Controls;

public class FlyoutTests
{
    [Fact]
    public Task Show_EntersContentAndReturnsToCallerOnlyOnUnhandledEscape() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var caller = new Button();
            var first = new Button();
            var last = new Button();
            var flyout = new Flyout
            {
                Content = new StackPanel
                {
                    Children =
                    {
                        new Button { IsEnabled = false },
                        first,
                        last,
                    },
                },
            };
            window.Tag = false;
            flyout.SetBinding(
                Flyout.IsOpenProperty,
                new Binding(nameof(window.Tag)) { Source = window, Mode = BindingMode.TwoWay }
            );
            window.Content = new StackPanel { Children = { caller, flyout } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(caller.Focus());

            flyout.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(first, Keyboard.FocusedElement);
            Assert.True(first.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
            Assert.Same(last, Keyboard.FocusedElement);
            last.KeyDown += (_, e) => e.Handled = true;
            Assert.True(Escape(last));
            Assert.True(flyout.IsOpen);
            Assert.True(last.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous)));
            Assert.Same(first, Keyboard.FocusedElement);

            Assert.True(Escape(first));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(flyout.IsOpen);
            Assert.Equal(false, window.Tag);
            Assert.True(BindingOperations.IsDataBound(flyout, Flyout.IsOpenProperty));
            Assert.Same(caller, Keyboard.FocusedElement);
        });

    [Fact]
    public Task TextOnlyPopup_ClosesWhenEscapeReachesTheCaller() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var caller = new Button();
            var flyout = new Flyout { Content = "Details" };
            window.Content = new StackPanel { Children = { caller, flyout } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(caller.Focus());
            flyout.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(flyout.IsOpen);
            Assert.True(Escape(Assert.IsAssignableFrom<UIElement>(Keyboard.FocusedElement)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(flyout.IsOpen);
            Assert.Same(caller, Keyboard.FocusedElement);
            Assert.False(Escape(caller));
        });

    [Fact]
    public Task Hide_RespectsNewFocusAndReopeningUsesTheNewCaller() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var caller = new Button();
            var other = new Button();
            var item = new Button();
            var flyout = new Flyout { Content = item };
            window.Content = new StackPanel { Children = { caller, other, flyout } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(caller.Focus());
            flyout.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(other.Focus());
            flyout.Hide();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(other, Keyboard.FocusedElement);

            flyout.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(item, Keyboard.FocusedElement);
            flyout.Hide();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(other, Keyboard.FocusedElement);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Hide_DoesNotFocusARecycledCaller(bool changeParameter) =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var caller = new Button();
            var item = new Button();
            var flyout = new Flyout { Content = item };
            window.Content = new StackPanel { Children = { caller, flyout } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(caller.Focus());
            flyout.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(item, Keyboard.FocusedElement);

            if (changeParameter)
            {
                caller.CommandParameter = new object();
            }
            else
            {
                caller.DataContext = new object();
            }

            flyout.Hide();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.NotSame(caller, Keyboard.FocusedElement);
        });

    [Fact]
    public Task Show_DoesNotCommitAnUnrelatedEditor() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var editor = new TextBox();
            var flyout = new Flyout { Content = new Button() };
            window.Tag = "Saved";
            editor.SetBinding(TextBox.TextProperty, new Binding(nameof(window.Tag)) { Source = window });
            window.Content = new StackPanel { Children = { editor, flyout } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(editor.Focus());
            editor.SetCurrentValue(TextBox.TextProperty, "Draft");

            flyout.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(GetPopup(flyout).IsOpen);
            Assert.Same(editor, Keyboard.FocusedElement);
            Assert.Equal("Saved", window.Tag);
            flyout.Hide();
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Popup_StopsMotionWithoutReplayingOnEnable(bool interrupt) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, interrupt);
            var flyout = new Flyout { Content = "Details" };
            window.Content = flyout;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Popup popup = GetPopup(flyout);
            flyout.Show();
            if (interrupt)
            {
                await ControlTestWindow.NextFrameAsync();
                Motion.SetIsEnabled(window, false);
            }

            await ControlTestWindow.NextFrameAsync();
            Assert.False(Motion.GetIsEnabled(popup.Child));
            Assert.Equal(PopupAnimation.None, popup.PopupAnimation);
            AssertVisible();
            Motion.SetIsEnabled(window, true);
            await ControlTestWindow.NextFrameAsync();
            AssertVisible();
            flyout.Hide();

            void AssertVisible()
            {
                Assert.True(popup.IsOpen);
                for (
                    DependencyObject? d = popup.Child;
                    d is UIElement element;
                    d = VisualTreeHelper.GetParent(d)
                )
                {
                    Assert.Equal(1, element.Opacity);
                    Assert.False(
                        DependencyPropertyHelper.GetValueSource(element, UIElement.OpacityProperty).IsAnimated
                    );
                }
            }
        });

    [Fact]
    public Task Retemplate_ClosingTheOldPopupDoesNotHideTheNewOne() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var flyout = new Flyout { Content = "Details" };
            flyout.SetValue(Popup.PopupAnimationProperty, PopupAnimation.None);
            window.Content = flyout;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Popup old = GetPopup(flyout);
            flyout.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(old.IsOpen);

            ControlTemplate original = flyout.Template;
            flyout.Template = new ControlTemplate(typeof(Flyout));
            flyout.ApplyTemplate();
            flyout.Template = original;
            flyout.ApplyTemplate();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Popup current = GetPopup(flyout);
            Assert.NotSame(old, current);
            Assert.False(old.IsOpen);
            Assert.True(flyout.IsOpen);
            Assert.True(current.IsOpen);
            flyout.Hide();
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CompactNumberBox_EscapeClosesTheFlyoutWithoutRevertingTheStep(bool fromEditor) =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var box = new NumberBox
            {
                Value = 7,
                SmallChange = 1,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Button trigger = Assert.IsType<Button>(
                box.Template.FindName("PART_CompactIncrementDecrementButton", box)
            );
            Button up = Assert.IsType<Button>(box.Template.FindName("PART_CompactIncrementButton", box));
            Flyout flyout = Assert.IsType<Flyout>(
                box.Template.FindName("PART_CompactIncrementDecrementFlyout", box)
            );
            UIElement caller = fromEditor ? box : trigger;
            Assert.True(caller.Focus());
            trigger.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(up, Keyboard.FocusedElement);
            up.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.True(Escape(up));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(flyout.IsOpen);
            Assert.Same(caller, Keyboard.FocusedElement);
            Assert.Equal(8d, box.Value);
        });

    private static Popup GetPopup(Flyout flyout) =>
        Assert.IsType<Popup>(flyout.Template.FindName("PART_Popup", flyout));

    private static bool Escape(UIElement target)
    {
        var args = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(target),
            Environment.TickCount,
            Key.Escape
        )
        {
            RoutedEvent = Keyboard.KeyDownEvent,
        };
        target.RaiseEvent(args);
        return args.Handled;
    }
}
