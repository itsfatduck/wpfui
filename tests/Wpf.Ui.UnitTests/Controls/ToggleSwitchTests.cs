// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Diagnostics;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class ToggleSwitchTests
{
    [Theory]
    [InlineData(true, 9)]
    [InlineData(false, -9)]
    public Task CancelPress_KeepsVisibleKnobOnCurrentSide(bool isChecked, double expectedX) =>
        ControlTestWindow.RunAsync(async window =>
        {
            ICommand command = Substitute.For<ICommand>();
            command.CanExecute(Arg.Any<object>()).Returns(true);
            var toggle = new TestToggle
            {
                Command = command,
                Style = (Style)window.FindResource("DefaultUiToggleSwitchStyle"),
                IsChecked = !isChecked,
            };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            toggle.IsChecked = isChecked;
            var name = isChecked ? "ActiveToggleEllipse" : "ToggleEllipse";
            Rectangle knob = Assert.IsType<Rectangle>(toggle.Template.FindName(name, toggle));
            var elapsed = Stopwatch.StartNew();
            while (knob.Opacity < 1 || Offset(knob) != expectedX)
            {
                Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5), "Slide did not finish");
                await Task.Delay(10, TestContext.Current.CancellationToken);
            }

            toggle.Press(true);
            Assert.Equal(17, knob.Width);
            toggle.Press(false);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(isChecked, toggle.IsChecked);
            command.DidNotReceiveWithAnyArgs().Execute(null);
            Assert.Equal(1, knob.Opacity);
            Assert.Equal(expectedX, Offset(knob));
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Slide_KeepsOneWholeKnobAgainstItsMatchingTrack(bool initial) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var toggle = new ToggleSwitch { IsChecked = initial };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Rectangle Layer(string name) => Assert.IsType<Rectangle>(toggle.Template.FindName(name, toggle));
            Rectangle on = Layer("ActiveToggleEllipse");
            Rectangle off = Layer("ToggleEllipse");
            Rectangle activeTrack = Layer("ActiveToggleRectangle");
            Rectangle inactiveTrack = Layer("ToggleRectangle");

            toggle.IsChecked = !initial;
            double target = initial ? -9 : 9;
            Assert.Equal(-target, Offset(on));
            Assert.Equal(-target, Offset(off));
            foreach (Rectangle layer in new[] { on, off, activeTrack, inactiveTrack })
            {
                bool active = layer == on || layer == activeTrack;
                Assert.Equal(active == initial ? 1 : 0, layer.Opacity);
                Assert.Equal(active == initial ? 0d : 1d, layer.GetAnimationBaseValue(UIElement.OpacityProperty));
            }

            Assert.Equal(target, on.RenderTransform.GetAnimationBaseValue(TranslateTransform.XProperty));
            Assert.Equal(target, off.RenderTransform.GetAnimationBaseValue(TranslateTransform.XProperty));
            var elapsed = Stopwatch.StartNew();
            while (Offset(on) != target || Offset(off) != target)
            {
                Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5), "Slide did not finish");
                await ControlTestWindow.NextFrameAsync();
                Assert.True(on.Opacity is 0 or 1);
                Assert.Equal(1 - on.Opacity, off.Opacity);
                Assert.Equal(on.Opacity, activeTrack.Opacity);
                Assert.Equal(off.Opacity, inactiveTrack.Opacity);
            }

            Assert.Equal(initial ? 0 : 1, on.Opacity);
        });

    [Fact]
    public Task Slide_LeavesBoundTemplateValuesAlone() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var toggle = new ToggleSwitch();
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Rectangle knob = Assert.IsType<Rectangle>(toggle.Template.FindName("ActiveToggleEllipse", toggle));
            var position = new TranslateTransform();
            knob.RenderTransform = position;
            knob.SetBinding(UIElement.OpacityProperty, new Binding { Source = 0.6 });
            BindingOperations.SetBinding(position, TranslateTransform.XProperty, new Binding { Source = 3d });

            toggle.IsChecked = true;
            Assert.True(BindingOperations.IsDataBound(knob, UIElement.OpacityProperty));
            Assert.True(BindingOperations.IsDataBound(position, TranslateTransform.XProperty));
            Motion.SetIsEnabled(toggle, false);
            Assert.Equal(0.6, knob.Opacity);
            Assert.Equal(3, position.X);
        });

    private static double Offset(Rectangle knob) =>
        Assert.IsType<TranslateTransform>(knob.RenderTransform).X;

    private sealed class TestToggle : ToggleSwitch
    {
        public void Press(bool pressed) => IsPressed = pressed;
    }
}
