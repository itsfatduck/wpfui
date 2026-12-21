// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Diagnostics;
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

    private static double Offset(Rectangle knob) =>
        Assert.IsType<TranslateTransform>(knob.RenderTransform).X;

    private sealed class TestToggle : ToggleSwitch
    {
        public void Press(bool pressed) => IsPressed = pressed;
    }
}
