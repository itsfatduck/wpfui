// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Diagnostics;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class PressMotionTests
{
    [Theory]
    [InlineData(true, 0.95, 0.95)]
    [InlineData(false, 0.66, 1.0)]
    public Task CancelWithoutMouseUp_RestoresTheGlyph(bool radio, double x, double y) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, true);
            (ButtonBase button, FrameworkElement glyph, Action<bool> press) = await ShowAsync(
                window,
                radio ? true : null
            );
            button.RaiseEvent(
                new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                {
                    RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent,
                }
            );
            press(true);
            Assert.True(HasAnimation(glyph));
            await WaitForScaleAsync(glyph, new Vector(x, y));

            press(false);
            await WaitForScaleAsync(glyph, new Vector(1, 1));
        });

    [Theory]
    [InlineData(true, false, 0.95, 0.95)]
    [InlineData(true, true, 0.95, 0.95)]
    [InlineData(false, false, 1.0, 1.0)]
    [InlineData(false, true, 1.0, 1.0)]
    [InlineData(null, false, 0.66, 1.0)]
    [InlineData(null, true, 0.66, 1.0)]
    public Task MotionOff_SettlesThePressWithoutReplay(
        bool? radioChecked,
        bool interrupt,
        double x,
        double y
    ) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, interrupt);
            (_, FrameworkElement glyph, Action<bool> press) = await ShowAsync(window, radioChecked);
            press(true);
            if (interrupt)
            {
                Assert.True(HasAnimation(glyph));
                await ControlTestWindow.NextFrameAsync();
                Motion.SetIsEnabled(window, false);
            }

            await ControlTestWindow.NextFrameAsync();
            AssertPressed();
            Motion.SetIsEnabled(window, true);
            await ControlTestWindow.NextFrameAsync();
            AssertPressed();

            Motion.SetIsEnabled(window, false);
            press(false);
            await ControlTestWindow.NextFrameAsync();
            Assert.Equal(new Vector(1, 1), Scale(glyph));
            Assert.Equal(radioChecked == false ? 0 : 1, glyph.Opacity);
            Assert.False(HasAnimation(glyph));

            void AssertPressed()
            {
                Assert.Equal(new Vector(x, y), Scale(glyph));
                Assert.Equal(1, glyph.Opacity);
                Assert.False(HasAnimation(glyph));
            }
        });

    private static async Task<(ButtonBase Button, FrameworkElement Glyph, Action<bool> Press)> ShowAsync(
        Window window,
        bool? radioChecked
    )
    {
        ButtonBase button;
        Action<bool> press;
        if (radioChecked is bool isChecked)
        {
            var radio = new TestRadioButton
            {
                Style = (Style)window.FindResource("DefaultRadioButtonStyle"),
                IsChecked = isChecked,
            };
            button = radio;
            press = radio.Press;
        }
        else
        {
            var pane = new TestPaneButton
            {
                Style = (Style)window.FindResource("BasePaneButtonStyle"),
                Icon = new SymbolIcon(SymbolRegular.LineHorizontal320),
            };
            button = pane;
            press = pane.Press;
        }

        button.IsHitTestVisible = false;
        window.Content = button;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        string name = radioChecked.HasValue ? "CheckGlyph" : "Icon";
        var glyph = (FrameworkElement)button.Template.FindName(name, button);
        return (button, glyph, press);
    }

    private static async Task WaitForScaleAsync(FrameworkElement glyph, Vector expected)
    {
        var elapsed = Stopwatch.StartNew();
        do
        {
            await ControlTestWindow.NextFrameAsync();
        }
        while (Scale(glyph) != expected && elapsed.Elapsed < TimeSpan.FromSeconds(3));

        Assert.Equal(expected, Scale(glyph));
    }

    private static Vector Scale(FrameworkElement glyph)
    {
        Matrix matrix = glyph.LayoutTransform.Value * glyph.RenderTransform.Value;
        return new Vector(matrix.M11, matrix.M22);
    }

    private static bool HasAnimation(FrameworkElement glyph) =>
        glyph.HasAnimatedProperties
        || glyph.LayoutTransform.HasAnimatedProperties
        || glyph.RenderTransform.HasAnimatedProperties;

    private sealed class TestRadioButton : System.Windows.Controls.RadioButton
    {
        public void Press(bool value) => IsPressed = value;
    }

    private sealed class TestPaneButton : Button
    {
        public void Press(bool value) => IsPressed = value;
    }
}
