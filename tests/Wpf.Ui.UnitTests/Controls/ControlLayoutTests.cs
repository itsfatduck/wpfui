// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class ControlLayoutTests
{
    [Fact]
    public Task FocusOutline_UsesTheHostBrushWhenItChanges() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var focus = new Control { Style = (Style)window.FindResource("DefaultControlFocusVisualStyle") };
            window.Content = focus;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Grid grid = Assert.IsType<Grid>(VisualTreeHelper.GetChild(focus, 0));
            Rectangle outer = Assert.Single(grid.Children.OfType<Rectangle>(), r => r.StrokeThickness == 2);

            window.Resources["KeyboardFocusBorderColorBrush"] = Brushes.Coral;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(Brushes.Coral, outer.Stroke);
        });

    [Fact]
    public Task CardAction_ChevronFollowsReadingDirection() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var card = new CardAction { Content = "Desktop" };
            window.Content = card;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            SymbolIcon icon = Assert.IsType<SymbolIcon>(card.Template.FindName("ChevronIcon", card));

            Assert.Equal(SymbolRegular.ChevronRight24, icon.Symbol);
            window.FlowDirection = FlowDirection.RightToLeft;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(SymbolRegular.ChevronLeft24, icon.Symbol);
            card.IsChevronVisible = false;
            Assert.Equal(Visibility.Collapsed, icon.Visibility);
        });

    [Fact]
    public Task Cards_ForwardFormattingToTheDisplayedContent() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var action = new CardAction { Content = 42, ContentStringFormat = "{0} GB" };
            var card = new CardControl
            {
                Header = "Drive",
                Content = 10,
                ContentStringFormat = "{0} GB",
            };
            window.Content = new StackPanel { Children = { action, card } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            foreach (ContentControl control in new ContentControl[] { action, card })
            {
                ContentPresenter presenter = Assert.IsType<ContentPresenter>(
                    control.Template.FindName("ContentPresenter", control)
                );
                Assert.Equal(control.ContentStringFormat, presenter.ContentStringFormat);
            }
        });

    [Fact]
    public Task ToolTip_PreservesCustomSpacingAndWrapsUnbrokenValues() =>
        ControlTestWindow.RunAsync(window =>
        {
            Border Measure(string text)
            {
                var tip = new ToolTip
                {
                    Style = (Style)window.FindResource("DefaultToolTipStyle"),
                    Resources = window.Resources,
                    MaxWidth = 200,
                    Padding = new Thickness(6, 4, 6, 4),
                    BorderThickness = new Thickness(2),
                    Content = text,
                };
                tip.Measure(new Size(200, 600));
                return Assert.IsType<Border>(tip.Template.FindName("Border", tip));
            }

            Border shortTip = Measure("Q:");
            Border longTip = Measure(new string('X', 64));
            Assert.True(longTip.DesiredSize.Height > shortTip.DesiredSize.Height);
            Assert.Equal(new Thickness(6, 4, 6, 4), longTip.Padding);
            Assert.Equal(new Thickness(2), longTip.BorderThickness);
            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public Task CheckBox_KeepsTheHitTargetWhenTheLabelChanges(FlowDirection direction) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.FlowDirection = direction;
            var box = new CheckBox { Content = "Select" };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Border icon = Assert.IsType<Border>(box.Template.FindName("ControlBorderIconPresenter", box));

            foreach (var content in new string?[] { null, string.Empty, "Select" })
            {
                box.Content = content;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.True(box.ActualWidth >= 32);
                Assert.True(box.ActualHeight >= 32);
                Assert.NotNull(box.InputHitTest(new Point(1, 1)));
                Assert.NotNull(box.InputHitTest(new Point(box.ActualWidth - 1, box.ActualHeight - 1)));

                Point center = icon.TranslatePoint(
                    new Point(icon.ActualWidth / 2, icon.ActualHeight / 2),
                    box
                );
                double x = string.IsNullOrEmpty(content) ? box.ActualWidth / 2 : icon.ActualWidth / 2;
                Assert.InRange(Math.Abs(center.X - x), 0, 1);
                Assert.InRange(Math.Abs(center.Y - (box.ActualHeight / 2)), 0, 1);
            }
        });

    [Theory]
    [InlineData(ElementPlacement.Left)]
    [InlineData(ElementPlacement.Right)]
    public Task ToggleSwitch_ReservesSpaceOnlyForTheDisplayedLabel(ElementPlacement position) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var toggle = new ToggleSwitch
            {
                LabelPosition = position,
                OnContent = "On",
                OffContent = string.Empty,
            };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Grid track = Assert.IsType<Grid>(toggle.Template.FindName("ToggleGrid", toggle));
            Assert.Equal(track.ActualWidth, toggle.ActualWidth);
            Assert.InRange(toggle.ActualHeight, 39, 41);
            Assert.NotNull(toggle.InputHitTest(new Point(toggle.ActualWidth / 2, 1)));

            toggle.IsChecked = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ContentPresenter label = Assert.IsType<ContentPresenter>(
                toggle.Template.FindName("ContentPresenter", toggle)
            );
            FrameworkElement first = position == ElementPlacement.Left ? label : track;
            FrameworkElement last = position == ElementPlacement.Left ? track : label;
            double gap = last.TranslatePoint(default, first).X - first.ActualWidth;
            Assert.InRange(gap, 11, 13);

            var icon = new FrameworkElementFactory(typeof(Border));
            icon.SetValue(FrameworkElement.WidthProperty, 14.0);
            toggle.ContentTemplate = new DataTemplate { VisualTree = icon };
            toggle.IsChecked = false;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            double templateGap = last.TranslatePoint(default, first).X - first.ActualWidth;
            Assert.InRange(templateGap, 11, 13);
        });

    [Fact]
    public Task ComboBox_ToggleCoversTheBottomEdgeWithSmallText() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var combo = new ComboBox
            {
                FontSize = 10,
                Items = { "Default" },
                SelectedIndex = 0,
            };
            window.Content = combo;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            FrameworkElement toggle = Assert.IsAssignableFrom<FrameworkElement>(
                combo.Template.FindName("ToggleButton", combo)
            );
            DependencyObject hit = Assert.IsAssignableFrom<DependencyObject>(
                combo.InputHitTest(new Point(combo.ActualWidth - 16, combo.ActualHeight - 3))
            );
            Assert.True(hit == toggle || toggle.IsAncestorOf(hit));
        });

    [Theory]
    [InlineData(120)]
    [InlineData(196)]
    public Task InlineNumberBox_LeavesRoomForTextWhenTheClearButtonAppears(double width) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var field = new NumberBox { Value = 42, Width = width };
            window.Content = field;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            field.SetCurrentValue(Wpf.Ui.Controls.TextBox.ShowClearButtonProperty, true);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            FrameworkElement Part(string name) =>
                Assert.IsAssignableFrom<FrameworkElement>(field.Template.FindName(name, field));

            Assert.True(Part("PART_ClearButton").IsVisible);
            Assert.InRange(Part("PART_ContentHost").ActualWidth, 16, field.ActualWidth);
            foreach (string name in new[] { "PART_InlineIncrementButton", "PART_InlineDecrementButton" })
            {
                FrameworkElement step = Part(name);
                Assert.InRange(step.ActualWidth, 23, 33);
                foreach (double x in new[] { 1, step.ActualWidth - 1 })
                {
                    Point p = step.TranslatePoint(new Point(x, step.ActualHeight / 2), field);
                    Visual hit = Assert.IsAssignableFrom<Visual>(field.InputHitTest(p));
                    Assert.True(hit == step || step.IsAncestorOf(hit));
                }
            }

            Assert.False(Part("PART_CompactIncrementDecrementFlyout").IsVisible);

            field.SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(Part("PART_CompactIncrementDecrementButton").IsVisible);
            Assert.False(Part("PART_InlineIncrementButton").IsVisible);
        });

    [Fact]
    public Task SingleLineInputs_AlignInAToolbarAndGrowForLargerText() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var text = new Wpf.Ui.Controls.TextBox { PlaceholderText = "Search" };
            var number = new NumberBox { Value = 42 };
            var combo = new ComboBox { Items = { "Automatic" }, SelectedIndex = 0 };
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { text, combo, number },
            };
            window.Content = panel;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            foreach (Control field in panel.Children)
            {
                Assert.InRange(field.ActualHeight, 31, 34);
                field.FontSize = 28;
            }

            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            foreach (Control field in panel.Children)
            {
                Assert.True(field.ActualHeight > 34);
            }
        });
}
