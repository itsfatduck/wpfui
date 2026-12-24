// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class MotionTests
{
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
}
