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

    [Theory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public Task CardControl_ReflowsTheEditorBelowALongHeaderAndBack(FlowDirection direction) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.FlowDirection = direction;
            window.Width = 760;
            window.Height = 340;
            var header = new System.Windows.Controls.TextBlock
            {
                Text = "Choose how taskbar buttons and labels appear when there is no more room.",
                TextWrapping = TextWrapping.Wrap,
            };
            var choice = new ComboBox
            {
                MaxWidth = 184,
                Items = { "Always", "When the taskbar is full on all displays" },
                SelectedIndex = 1,
            };
            var source = new System.Windows.Controls.Button { Width = 40, Content = "..." };
            Grid.SetColumn(source, 1);
            var editor = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(),
                    new ColumnDefinition { Width = GridLength.Auto },
                },
                Children = { choice, source },
            };
            var card = new CardControl
            {
                Icon = new SymbolIcon(SymbolRegular.Globe24),
                Header = header,
                Content = editor,
            };
            window.Content = card;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            void AssertInline()
            {
                Point start = editor.TranslatePoint(default, header);
                Assert.InRange(start.X - header.ActualWidth, 15, 17);
                Assert.InRange(Math.Abs(start.Y + ((editor.ActualHeight - header.ActualHeight) / 2)), 0, 1);
            }

            AssertInline();
            card.Width = 356;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Point stacked = editor.TranslatePoint(default, header);
            Assert.InRange(Math.Abs(stacked.X), 0, 1);
            Assert.InRange(stacked.Y - header.ActualHeight, 7, 9);
            Assert.True(header.ActualWidth >= editor.ActualWidth);

            card.Width = 220;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.InRange(editor.TranslatePoint(default, card).X, 16, 18);
            double end = source.TranslatePoint(new Point(source.ActualWidth, 0), card).X;
            Assert.InRange(card.ActualWidth - end, 16, 18);
            Point center = source.TranslatePoint(
                new Point(source.ActualWidth / 2, source.ActualHeight / 2),
                card
            );
            Visual hit = Assert.IsAssignableFrom<Visual>(card.InputHitTest(center));
            Assert.True(hit == source || source.IsAncestorOf(hit));

            card.Width = double.NaN;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertInline();
            Assert.Equal(1, choice.SelectedIndex);
        });

    [Fact]
    public Task CardControl_ReflowKeepsFocusAndThePendingEdit() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            window.Width = 640;
            window.Height = 300;
            var editor = new System.Windows.Controls.TextBox { Width = 180 };
            var header = new System.Windows.Controls.TextBlock
            {
                Text = "Enter the name that will appear on the lock screen.",
                TextWrapping = TextWrapping.Wrap,
            };
            var card = new CardControl
            {
                Header = header,
                Content = editor,
                Tag = "Saved",
            };
            editor.SetBinding(
                System.Windows.Controls.TextBox.TextProperty,
                new Binding("Tag") { Source = card }
            );
            window.Content = card;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(editor.Focus());
            editor.SelectAll();
            editor.SelectedText = "Pending";

            card.Width = 280;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(editor.TranslatePoint(default, header).Y > header.ActualHeight);
            Assert.True(editor.IsKeyboardFocusWithin);
            Assert.Equal("Pending", editor.Text);
            Assert.Equal("Saved", card.Tag);
        });

    [Fact]
    public Task CardControl_KeepsShortAndSinglePartRowsInline() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var header = new Border { Height = 24, MinWidth = 32 };
            var editor = new Border { Width = 120, Height = 32 };
            var card = new CardControl
            {
                Width = 240,
                Header = header,
                Content = editor,
            };
            window.Content = card;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.InRange(editor.TranslatePoint(default, header).X - header.ActualWidth, 15, 17);
            double trailing = editor.TranslatePoint(default, card).X;

            card.Header = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(trailing, editor.TranslatePoint(default, card).X);
            Assert.InRange(card.ActualHeight, 57, 59);

            card.Content = null;
            card.Header = header;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.InRange(card.ActualWidth - header.ActualWidth, 33, 35);
            Assert.InRange(card.ActualHeight, 49, 51);
        });

    [Theory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public Task ToggleSwitch_StateLabelsKeepTheTrackInPlaceWhenToggled(FlowDirection direction) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var toggle = new ToggleSwitch
            {
                FlowDirection = direction,
                HorizontalAlignment = HorizontalAlignment.Right,
                ContentTemplate = (DataTemplate)window.FindResource("ToggleStateLabelTemplate"),
                OffContent = "Desligado",
                OnContent = "Ligado",
            };
            window.Content = toggle;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Grid track = Assert.IsType<Grid>(toggle.Template.FindName("ToggleGrid", toggle));
            double start = track.TranslatePoint(default, window).X;
            double width = toggle.ActualWidth;

            toggle.IsChecked = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(width, toggle.ActualWidth);
            Assert.Equal(start, track.TranslatePoint(default, window).X);

            toggle.OffContent = "Tắt";
            toggle.OnContent = "Bật";
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(toggle.ActualWidth < width);
        });

    [Fact]
    public Task ToolTip_ResizesItsPopupWhenSpacingChangesWhileClosed() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var tip = new ToolTip
            {
                Style = (Style)window.FindResource("DefaultToolTipStyle"),
                Resources = window.Resources,
                PlacementTarget = window,
                Content = "Current version",
                Opacity = 0,
            };
            Motion.SetIsEnabled(tip, false);
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            tip.Closed += (_, _) => closed.TrySetResult();
            try
            {
                tip.IsOpen = true;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                double initialWidth = tip.ActualWidth;
                tip.IsOpen = false;
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

                tip.Padding = new Thickness(17, 9, 13, 6);
                tip.BorderThickness = new Thickness(3, 2, 4, 1);
                tip.IsOpen = true;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

                Border border = Assert.IsType<Border>(tip.Template.FindName("Border", tip));
                FrameworkElement popup = Assert.IsAssignableFrom<FrameworkElement>(
                    PresentationSource.FromVisual(tip)?.RootVisual
                );
                Point edge = border.TranslatePoint(new Point(border.ActualWidth, border.ActualHeight), popup);
                Assert.Equal(tip.Padding, border.Padding);
                Assert.Equal(tip.BorderThickness, border.BorderThickness);
                Assert.True(tip.ActualWidth > initialWidth);
                Assert.InRange(popup.ActualWidth - edge.X - tip.Margin.Right, -1, 1);
                Assert.InRange(popup.ActualHeight - edge.Y - tip.Margin.Bottom, -1, 1);
            }
            finally
            {
                tip.IsOpen = false;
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
