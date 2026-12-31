// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class MotionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Click_WhenCommandBecomesBusy_KeepsSlidingUntilMotionIsDisabled(bool initial) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var command = new PendingCommand();
            var toggle = new ClickableSwitch
            {
                Style = (Style)window.FindResource("DefaultUiToggleSwitchStyle"),
                IsChecked = initial,
                Content = "Smooth scrolling",
                Command = command,
            };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Rectangle Layer(string name) => Assert.IsType<Rectangle>(toggle.Template.FindName(name, toggle));
            Rectangle knob = Layer(initial ? "ToggleEllipse" : "ActiveToggleEllipse");
            Rectangle track = Layer(initial ? "ToggleRectangle" : "ActiveToggleRectangle");
            Rectangle previous = Layer(initial ? "ActiveToggleRectangle" : "ToggleRectangle");
            ContentPresenter label = Assert.IsType<ContentPresenter>(
                toggle.Template.FindName("ContentPresenter", toggle)
            );
            IToggleProvider peer = Assert.IsAssignableFrom<IToggleProvider>(
                UIElementAutomationPeer.CreatePeerForElement(toggle).GetPattern(PatternInterface.Toggle)
            );
            toggle.Click += (_, _) => Assert.True(knob.RenderTransform.HasAnimatedProperties);

            toggle.ClickNow();

            Assert.False(toggle.IsEnabled);
            Assert.Throws<ElementNotEnabledException>(peer.Toggle);
            Assert.Equal(1, command.Executions);
            Assert.Equal(!initial, toggle.IsChecked);
            Assert.True(label.IsVisible && label.Opacity > 0);
            Assert.Equal(toggle.Content, label.Content);
            Assert.True(track.IsVisible && track.Opacity + previous.Opacity > 0);
            TranslateTransform position = Assert.IsType<TranslateTransform>(knob.RenderTransform);
            Assert.True(position.HasAnimatedProperties);
            Assert.Equal(initial ? 9 : -9, position.X);

            Motion.SetIsEnabled(window, false);
            AssertSettled();
            command.Complete();
            Assert.True(toggle.IsEnabled);
            Motion.SetIsEnabled(window, true);
            await ControlTestWindow.NextFrameAsync();
            AssertSettled();

            void AssertSettled()
            {
                Assert.False(position.HasAnimatedProperties);
                Assert.Equal(initial ? -9 : 9, position.X);
                Assert.Equal(1, knob.Opacity);
                Assert.Equal(1, track.Opacity);
                Assert.Equal(0, previous.Opacity);
            }
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BusyClick_FirstFrameKeepsTheStartingKnobAndShowsTheNewLabel(bool initial) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var command = new PendingCommand();
            var toggle = new ClickableSwitch
            {
                Style = (Style)window.FindResource("DefaultUiToggleSwitchStyle"),
                ContentTemplate = (DataTemplate)window.FindResource("ToggleStateLabelTemplate"),
                OffContent = "Off",
                OnContent = "On",
                IsChecked = initial,
                Command = command,
            };
            command.CanExecuteChanged += (_, _) => toggle.IsBusy = !command.CanExecute(null);
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Rectangle knob = Assert.IsType<Rectangle>(
                toggle.Template.FindName(initial ? "ActiveToggleEllipse" : "ToggleEllipse", toggle)
            );
            ContentPresenter presenter = Assert.IsType<ContentPresenter>(
                toggle.Template.FindName("ContentPresenter", toggle)
            );
            Grid labels = Assert.IsType<Grid>(VisualTreeHelper.GetChild(presenter, 0));
            string[] VisibleLabels() =>
                labels.Children.OfType<System.Windows.Controls.TextBlock>()
                    .Where(text => text.IsVisible && text.Opacity * labels.Opacity * presenter.Opacity > 0)
                    .Select(text => text.Text)
                    .ToArray();

            Assert.Equal(initial ? "On" : "Off", Assert.Single(VisibleLabels()));
            toggle.ClickNow();
            Assert.True(toggle.IsBusy);
            (double X, double Opacity, bool Animated, string[] Labels)? firstFrame = null;
            void Capture(object? sender, EventArgs args) =>
                firstFrame ??= (
                    knob.RenderTransform.Value.OffsetX,
                    knob.IsVisible ? knob.Opacity : 0,
                    knob.RenderTransform.HasAnimatedProperties,
                    VisibleLabels()
                );

            CompositionTarget.Rendering += Capture;
            try
            {
                await ControlTestWindow.NextFrameAsync();
            }
            finally
            {
                CompositionTarget.Rendering -= Capture;
            }

            (double X, double Opacity, bool Animated, string[] Labels) frame = Assert.NotNull(firstFrame);
            Assert.Equal(initial ? 9 : -9, frame.X);
            Assert.Equal(1, frame.Opacity);
            Assert.True(frame.Animated);
            Assert.Equal(initial ? "Off" : "On", Assert.Single(frame.Labels));
        });

    [Fact]
    public Task AutomationToggle_RunsTheCommandOnceWheneverAvailable() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var command = new PendingCommand();
            var toggle = new ToggleSwitch { Command = command };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            IToggleProvider peer = Assert.IsAssignableFrom<IToggleProvider>(
                UIElementAutomationPeer.CreatePeerForElement(toggle).GetPattern(PatternInterface.Toggle)
            );

            peer.Toggle();
            Assert.Equal(ToggleState.On, peer.ToggleState);
            Assert.Equal(1, command.Executions);
            Assert.Throws<ElementNotEnabledException>(peer.Toggle);
            Assert.Equal(ToggleState.On, peer.ToggleState);

            command.Complete();
            peer.Toggle();
            Assert.Equal(ToggleState.Off, peer.ToggleState);
            Assert.Equal(2, command.Executions);
        });

    [Fact]
    public Task Busy_PreservesTheLabelAndTrackWithoutOverridingDisabledState() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var toggle = new ToggleSwitch { IsChecked = true, OnContent = "On" };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Rectangle track = Assert.IsType<Rectangle>(
                toggle.Template.FindName("ActiveToggleRectangle", toggle)
            );
            Brush text = toggle.Foreground;
            Brush fill = track.Fill;

            toggle.IsBusy = true;
            Assert.False(toggle.IsEnabled);
            Assert.Same(text, toggle.Foreground);
            Assert.Same(fill, track.Fill);

            toggle.IsEnabled = false;
            toggle.IsBusy = false;
            Assert.False(toggle.IsEnabled);
            Assert.NotSame(text, toggle.Foreground);
            toggle.IsEnabled = true;
            Assert.True(toggle.IsEnabled);
            Assert.Same(text, toggle.Foreground);
        });

    [Fact]
    public Task DisabledBeforeFirstNavigation_CrossesFrameBoundary() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var frame = new NavigationViewContentPresenter { TransitionDuration = 0 };
            window.Content = frame;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var toggle = new ToggleSwitch();
            var page = new Page { Content = toggle };
            Assert.True(frame.Navigate(page));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.True(toggle.IsLoaded);
            Assert.False(Motion.GetIsEnabled(toggle));
            Motion.SetIsEnabled(window, true);
            Assert.True(Motion.GetIsEnabled(toggle));
            Motion.SetIsEnabled(page, false);
            Assert.False(Motion.GetIsEnabled(toggle));
            Assert.True(Motion.GetIsEnabled(frame));
        });

    [Fact]
    public Task DisableDuringCheck_ShowsFinalStateWithoutReplayingOnEnable() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var toggle = new ToggleSwitch();
            var box = new CheckBox { IsThreeState = true };
            var panel = new StackPanel { Children = { toggle, box } };
            window.Content = panel;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Rectangle knob = Assert.IsType<Rectangle>(
                toggle.Template.FindName("ActiveToggleEllipse", toggle)
            );
            SymbolIcon icon = Assert.IsType<SymbolIcon>(box.Template.FindName("ControlIcon", box));
            Assert.True(Motion.GetIsEnabled(toggle));
            toggle.IsChecked = true;
            box.IsChecked = true;
            Assert.True(knob.HasAnimatedProperties);
            Assert.True(icon.HasAnimatedProperties);
            await Dispatcher.Yield(DispatcherPriority.Loaded);

            Motion.SetIsEnabled(window, false);
            Assert.False(Motion.GetIsEnabled(box));
            await ControlTestWindow.NextFrameAsync();
            AssertOn(knob, icon);
            toggle.IsChecked = false;
            box.IsChecked = null;
            Assert.Equal(0, knob.Opacity);
            Assert.Equal(-9, Assert.IsType<TranslateTransform>(knob.RenderTransform).X);
            Assert.Equal(SymbolRegular.Subtract16, icon.Symbol);
            Assert.Equal(new Rect(icon.RenderSize), Assert.IsType<RectangleGeometry>(icon.Clip).Rect);

            toggle.IsChecked = true;
            box.IsChecked = true;
            AssertOn(knob, icon);
            Motion.SetIsEnabled(window, true);
            await ControlTestWindow.NextFrameAsync();
            AssertOn(knob, icon);
        });

    [Fact]
    public Task UnloadDuringTransition_SettlesControlsForReuse() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var toggle = new ToggleSwitch();
            var box = new CheckBox();
            var content = new StackPanel { Children = { toggle, box } };
            window.Content = content;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            toggle.IsChecked = true;
            toggle.IsChecked = false;
            toggle.IsChecked = true;
            box.IsChecked = true;
            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(toggle.IsLoaded);

            window.Content = content;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertOn(
                Assert.IsType<Rectangle>(toggle.Template.FindName("ActiveToggleEllipse", toggle)),
                Assert.IsType<SymbolIcon>(box.Template.FindName("ControlIcon", box))
            );
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ReverseBeforeFirstFrame_DoesNotJumpToTheOtherSide(bool initial) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var toggle = new ToggleSwitch { IsChecked = initial };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            string name = initial ? "ActiveToggleEllipse" : "ToggleEllipse";
            Rectangle knob = Assert.IsType<Rectangle>(toggle.Template.FindName(name, toggle));

            toggle.IsChecked = !initial;
            Assert.Equal(1, knob.Opacity);
            Assert.Equal(initial ? 9 : -9, Assert.IsType<TranslateTransform>(knob.RenderTransform).X);
            toggle.IsChecked = initial;
            await ControlTestWindow.NextFrameAsync();

            Assert.Equal(1, knob.Opacity);
            Assert.Equal(initial ? 9 : -9, Assert.IsType<TranslateTransform>(knob.RenderTransform).X);
            Assert.False(knob.HasAnimatedProperties);
        });

    [Fact]
    public Task CustomTemplate_RetainsItsOwnBindingsAndPositions() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var factory = new FrameworkElementFactory(typeof(Rectangle), "ToggleEllipse");
            factory.SetBinding(UIElement.OpacityProperty, new Binding());
            factory.SetValue(UIElement.RenderTransformProperty, new TranslateTransform(3, 1));
            var toggle = new ToggleSwitch
            {
                Template = new ControlTemplate(typeof(ToggleSwitch)) { VisualTree = factory },
                DataContext = 0.6,
            };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Rectangle part = Assert.IsType<Rectangle>(toggle.Template.FindName("ToggleEllipse", toggle));
            toggle.IsChecked = true;
            Motion.SetIsEnabled(toggle, false);
            toggle.DataContext = 0.8;
            await Dispatcher.Yield(DispatcherPriority.DataBind);

            Assert.True(BindingOperations.IsDataBound(part, UIElement.OpacityProperty));
            Assert.Equal(0.8, part.Opacity);
            Assert.Equal(3, Assert.IsType<TranslateTransform>(part.RenderTransform).X);
            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(BindingOperations.IsDataBound(part, UIElement.OpacityProperty));
        });

    private static void AssertOn(Rectangle knob, SymbolIcon icon)
    {
        Assert.Equal(1, knob.Opacity);
        Assert.Equal(9, Assert.IsType<TranslateTransform>(knob.RenderTransform).X);
        Assert.False(knob.HasAnimatedProperties);
        Assert.Equal(SymbolRegular.Checkmark48, icon.Symbol);
        Assert.Equal(new Rect(icon.RenderSize), Assert.IsType<RectangleGeometry>(icon.Clip).Rect);
        Assert.False(icon.HasAnimatedProperties);
    }

    private sealed class ClickableSwitch : ToggleSwitch
    {
        public void ClickNow() => OnClick();
    }

    private sealed class PendingCommand : ICommand
    {
        private bool _busy;

        public int Executions { get; private set; }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => !_busy;

        public void Execute(object? parameter)
        {
            Executions++;
            _busy = true;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Complete()
        {
            _busy = false;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
