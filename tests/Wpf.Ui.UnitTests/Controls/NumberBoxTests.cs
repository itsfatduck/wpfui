// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class NumberBoxTests
{
    [Theory]
    [InlineData(NumberBoxSpinButtonPlacementMode.Inline, "PART_InlineIncrementButton")]
    [InlineData(NumberBoxSpinButtonPlacementMode.Compact, "PART_CompactIncrementDecrementButton")]
    public Task SpinButton_StaysCenteredWithZeroPadding(
        NumberBoxSpinButtonPlacementMode placement,
        string partName
    ) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new NumberBox
            {
                SpinButtonPlacementMode = placement,
                Padding = new Thickness(0),
                Height = 52,
            };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ButtonBase spin = Part(box, partName);
            Point center = spin.TranslatePoint(new Point(spin.ActualWidth / 2, spin.ActualHeight / 2), box);

            Assert.True(spin.IsVisible);
            Assert.InRange(Math.Abs(center.Y - (box.ActualHeight / 2)), 0, 1);
            Assert.Same(Cursors.Arrow, Query(spin));
            Assert.Same(Cursors.IBeam, Query(box));

            static Cursor Query(UIElement target)
            {
                var e = new QueryCursorEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
                {
                    RoutedEvent = Mouse.QueryCursorEvent,
                };
                target.RaiseEvent(e);
                return e.Cursor;
            }
        });

    [Theory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public Task CompactFlyout_SharesTheSpinButtonSlot(FlowDirection flow) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new NumberBox
            {
                FlowDirection = flow,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
                Value = 123,
                Width = 160,
            };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            (ButtonBase spin, Flyout flyout) = CompactParts(box);
            Point center = Center(spin);
            double gap = box.ActualWidth - center.X - (spin.ActualWidth / 2);
            var margin = (Thickness)box.FindResource("NumberBoxButtonMargin");

            Assert.InRange(gap, margin.Right, margin.Right + 2);
            Assert.InRange((Center(flyout) - center).Length, 0, 1);
            DependencyObject hit = Assert.IsAssignableFrom<DependencyObject>(box.InputHitTest(center));
            Assert.True(hit == spin || spin.IsAncestorOf(hit));

            Point Center(FrameworkElement element) =>
                element.TranslatePoint(new Point(element.ActualWidth / 2, element.ActualHeight / 2), box);
        });

    [Theory]
    [InlineData(NumberBoxSpinButtonPlacementMode.Hidden, false, false)]
    [InlineData(NumberBoxSpinButtonPlacementMode.Hidden, true, false)]
    [InlineData(NumberBoxSpinButtonPlacementMode.Inline, false, false)]
    [InlineData(NumberBoxSpinButtonPlacementMode.Inline, true, false)]
    [InlineData(NumberBoxSpinButtonPlacementMode.Hidden, false, true)]
    [InlineData(NumberBoxSpinButtonPlacementMode.Inline, true, true)]
    public Task LeavingCompactMode_ClosesTheFlyoutAndIgnoresPendingClicks(
        NumberBoxSpinButtonPlacementMode placement,
        bool startOpen,
        bool returnImmediately
    ) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new NumberBox
            {
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
                Value = 4,
            };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            (ButtonBase open, Flyout flyout) = CompactParts(box);
            ButtonBase pending = open;
            if (startOpen)
            {
                Invoke(open);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                pending = Part(box, "PART_CompactDecrementButton");
                Assert.True(pending.IsVisible);
            }

            Invoke(pending);
            box.SpinButtonPlacementMode = placement;
            if (returnImmediately)
            {
                box.SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact;
            }

            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(4, box.Value);
            Assert.False(flyout.IsOpen);
            Assert.Equal(returnImmediately, open.IsVisible);

            box.SpinButtonPlacementMode = placement;
            box.SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact;
            Invoke(open);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(flyout.IsOpen);
            flyout.Hide();
        });

    [Fact]
    public Task ReplacingTheTemplate_IgnoresAnOpenQueuedByTheOldButton() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new NumberBox { SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ButtonBase open = CompactParts(box).Open;
            ControlTemplate template = box.Template;

            Invoke(open);
            box.Template = null;
            box.Template = template;
            box.ApplyTemplate();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            (ButtonBase replacement, Flyout flyout) = CompactParts(box);
            Assert.NotSame(open, replacement);
            Assert.False(flyout.IsOpen);
            Invoke(replacement);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(flyout.IsOpen);
            flyout.Hide();
        });

    [Fact]
    public Task ReadOnly_ProtectsAnExplicitInlinePlacement() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var source = new ValueSource();
            var box = new NumberBox
            {
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
                IsReadOnly = true,
            };
            box.SetBinding(
                NumberBox.ValueProperty,
                new Binding(nameof(source.Value))
                {
                    Source = source,
                    UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
                }
            );
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ButtonBase up = Part(box, "PART_InlineIncrementButton");
            ButtonBase down = Part(box, "PART_InlineDecrementButton");
            if (up.IsEnabled)
            {
                Invoke(up);
            }

            Assert.Empty(source.Writes);
            Assert.Equal(4, box.Value);
            Assert.False(up.IsVisible && up.IsEnabled);
            Assert.False(down.IsVisible && down.IsEnabled);

            box.IsReadOnly = false;
            Assert.True(up.IsVisible);
            Invoke(up);
            Assert.Equal(5, Assert.Single(source.Writes));
        });

    [Fact]
    public Task ReadOnly_IgnoresASpinQueuedFromTheOpenCompactFlyout() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new NumberBox { Value = 4 };
            box.SetBinding(
                NumberBox.SpinButtonPlacementModeProperty,
                new Binding { Source = NumberBoxSpinButtonPlacementMode.Compact }
            );
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ButtonBase open = Part(box, "PART_CompactIncrementDecrementButton");
            Invoke(open);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ButtonBase down = Part(box, "PART_CompactDecrementButton");
            Assert.True(down.IsVisible);

            Invoke(down);
            box.IsReadOnly = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(4, box.Value);
            Assert.False(open.IsVisible && open.IsEnabled);
            Assert.False(down.IsVisible && down.IsEnabled);
            box.IsReadOnly = false;
            Assert.True(open.IsVisible);
            Assert.True(BindingOperations.IsDataBound(box, NumberBox.SpinButtonPlacementModeProperty));
            Invoke(open);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(down.IsVisible);
            Invoke(down);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(3, box.Value);
        });

    [Theory]
    [InlineData(UpdateSourceTrigger.LostFocus)]
    [InlineData(UpdateSourceTrigger.PropertyChanged)]
    public Task ScrollingThenLeaving_DoesNotCommitRoundedDisplayText(UpdateSourceTrigger trigger) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var source = new ValueSource(12.34567);
            var box = new NumberBox { Focusable = false, MaxDecimalPlaces = 2 };
            box.SetBinding(
                NumberBox.ValueProperty,
                new Binding(nameof(source.Value)) { Source = source, UpdateSourceTrigger = trigger }
            );
            var scroll = new ScrollViewer
            {
                Content = new StackPanel
                {
                    Children =
                    {
                        box,
                        new Border { Height = 500 },
                    },
                },
            };
            window.Content = scroll;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(12.35.ToString(), box.Text);
            FocusManager.SetFocusedElement(window, box);
            Assert.True(box.IsFocused);
            ScrollViewer input = Assert.IsAssignableFrom<ScrollViewer>(
                box.Template.FindName("PART_ContentHost", box)
            );
            input.RaiseEvent(
                new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120)
                {
                    RoutedEvent = Mouse.MouseWheelEvent,
                }
            );
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(scroll.VerticalOffset > 0);
            Assert.Empty(source.Writes);

            FocusManager.SetFocusedElement(window, null);
            Assert.Equal(12.34567, box.Value);
            Assert.Empty(source.Writes);

            box.MaxDecimalPlaces = 4;
            Assert.Equal(12.3457.ToString(), box.Text);
            Assert.Empty(source.Writes);
            FocusManager.SetFocusedElement(window, box);
            box.Text = "-";
            box.MaxDecimalPlaces = 3;
            Assert.Equal("-", box.Text);
            box.Text = 7.54321.ToString();
            ReleaseKey(box, Key.Enter);
            Assert.Equal(7.543.ToString(), box.Text);
            FocusManager.SetFocusedElement(window, null);
            Assert.Equal(7.54321, Assert.Single(source.Writes));
        });

    [Fact]
    public Task Formatting_UsesTheCurrentPrecisionRegardlessOfInitializationOrder() =>
        ControlTestWindow.RunAsync(async window =>
        {
            INumberFormatter formatter = Substitute.For<INumberFormatter, INumberParser>();
            formatter.FormatDouble(12.35).Returns("formatted");
            var first = new NumberBox
            {
                Value = 12.34567,
                MaxDecimalPlaces = 2,
                NumberFormatter = formatter,
            };
            var second = new NumberBox
            {
                NumberFormatter = formatter,
                MaxDecimalPlaces = 2,
                Value = 12.34567,
            };
            Assert.Equal("formatted", first.Text);
            Assert.Equal(first.Text, second.Text);

            first.NumberFormatter = new ValidateNumberFormatter();
            first.MaxDecimalPlaces = -1;
            Assert.Equal(0, first.MaxDecimalPlaces);
            Assert.Equal("12", first.Text);
            first.MaxDecimalPlaces = 16;
            Assert.Equal(15, first.MaxDecimalPlaces);
            Assert.Equal(12.34567.ToString(), first.Text);

            window.Content = first;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            first.Text = string.Empty;
            ControlTemplate template = first.Template;
            first.Template = null;
            first.Template = template;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Empty(first.Text);
            Assert.Equal(12.34567, first.Value);
        });

    [Theory]
    [InlineData(1000, 2000, 1000, "1", 1000)]
    [InlineData(0, 99, 99, "400", 99)]
    [InlineData(1000, 2000, 1800, "1", 1000)]
    [InlineData(1000, 2000, 1000, "1500", 1500)]
    [InlineData(7, 7, 7, "-1", 7)]
    public Task Enter_ShowsOnlyTheCommittedValue(
        double minimum,
        double maximum,
        double initial,
        string input,
        double expected
    ) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new NumberBox
            {
                Minimum = minimum,
                Maximum = maximum,
                Value = initial,
            };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            box.Text = input;
            Assert.Equal(initial, box.Value);

            var texts = new List<string>();
            var values = new List<double?>();
            void OnTextChanged(object sender, TextChangedEventArgs e) => texts.Add(box.Text);
            void OnValueChanged(object sender, NumberBoxValueChangedEventArgs e) => values.Add(e.NewValue);

            box.TextChanged += OnTextChanged;
            box.ValueChanged += OnValueChanged;
            try
            {
                ReleaseKey(box, Key.Enter);
            }
            finally
            {
                box.TextChanged -= OnTextChanged;
                box.ValueChanged -= OnValueChanged;
            }

            Assert.NotNull(box.NumberFormatter);
            string formatted = box.NumberFormatter.FormatDouble(expected);
            Assert.Equal(expected, box.Value);
            Assert.Equal(formatted, box.Text);
            Assert.Equal(formatted.Length, box.CaretIndex);
            Assert.All(texts, text => Assert.Equal(formatted, text));
            if (initial == expected)
            {
                Assert.Empty(values);
            }
            else
            {
                Assert.Equal(expected, Assert.Single(values));
            }
        });

    [Theory]
    [InlineData(UpdateSourceTrigger.Default)]
    [InlineData(UpdateSourceTrigger.LostFocus)]
    [InlineData(UpdateSourceTrigger.PropertyChanged)]
    public Task FocusLoss_CommitsOnlyTheLastPendingEdit(UpdateSourceTrigger trigger) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var source = new ValueSource();
            NumberBox box = await FocusEditorAsync(window, source, trigger);
            box.Text = "7";
            ReleaseKey(box, Key.Enter);
            Assert.Equal(7, box.Value);

            box.Text = "9";
            double?[] confirmed = trigger == UpdateSourceTrigger.PropertyChanged ? [7] : [];
            Assert.Equal(confirmed, source.Writes);
            FocusManager.SetFocusedElement(window, null);

            Assert.Equal(9, box.Value);
            Assert.Equal([.. confirmed, 9], source.Writes);
            Assert.True(BindingOperations.IsDataBound(box, NumberBox.ValueProperty));
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FocusLoss_ExplicitBindingWaitsForUpdateSource(bool pressEnter) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var source = new ValueSource();
            NumberBox box = await FocusEditorAsync(window, source, UpdateSourceTrigger.Explicit);
            box.Text = "9";
            if (pressEnter)
            {
                ReleaseKey(box, Key.Enter);
                Assert.Equal(9, box.Value);
            }

            FocusManager.SetFocusedElement(window, null);
            Assert.Equal(9, box.Value);
            Assert.Empty(source.Writes);

            BindingExpression binding = Assert.IsType<BindingExpression>(
                box.GetBindingExpression(NumberBox.ValueProperty)
            );
            binding.UpdateSource();
            Assert.Equal(9, Assert.Single(source.Writes));
        });

    private static async Task<NumberBox> FocusEditorAsync(
        Window window,
        ValueSource source,
        UpdateSourceTrigger trigger
    )
    {
        var box = new NumberBox { Focusable = false };
        box.SetBinding(
            NumberBox.ValueProperty,
            new Binding(nameof(ValueSource.Value)) { Source = source, UpdateSourceTrigger = trigger }
        );
        window.Content = box;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

        // Move logical focus only. Raising the event directly would skip OnLostFocus.
        FocusManager.SetFocusedElement(window, box);
        Assert.True(box.IsFocused);
        return box;
    }

    [Theory]
    [InlineData(Key.Enter, 9)]
    [InlineData(Key.Escape, 4)]
    public Task Paste_DoesNotCommitTheTextBeingReplaced(Key key, double expected) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new NumberBox { Value = 4 };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            box.Text = "7";
            box.SelectAll();
            var data = new DataObject(DataFormats.UnicodeText, "9");
            var paste = new DataObjectPastingEventArgs(data, false, DataFormats.UnicodeText);
            box.RaiseEvent(paste);
            Assert.False(paste.CommandCancelled);
            Assert.Equal(4, box.Value);

            box.SelectedText = "9";
            Assert.Equal(4, box.Value);
            ReleaseKey(box, key);
            Assert.Equal(expected, box.Value);
            Assert.Equal(expected.ToString(), box.Text);
        });

    [Fact]
    public Task ValueChanged_ReportsOnlyChangesToTheEffectiveValue() =>
        ControlTestWindow.RunAsync(window =>
        {
            var box = new NumberBox
            {
                Minimum = 1000,
                Maximum = 2000,
                Value = 1500,
            };
            var changes = new List<(double? Old, double? New)>();
            box.ValueChanged += (_, e) =>
            {
                Assert.Equal(box.Value, e.NewValue);
                changes.Add((e.OldValue, e.NewValue));
            };

            box.Value = 12;
            box.Value = 15;
            box.Value = 4000;
            box.Value = null;

            Assert.Equal([(1500d, 1000d), (1000d, 2000d), (2000d, null)], changes);
            return Task.CompletedTask;
        });

    [Theory]
    [InlineData("NaN")]
    [InlineData("1e999")]
    [InlineData("-1e999")]
    public Task Enter_DiscardsNonFiniteInput(string input) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new NumberBox { Value = 7 };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var changes = 0;
            box.ValueChanged += (_, _) => changes++;

            box.Text = input;
            ReleaseKey(box, Key.Enter);

            Assert.Equal(7, box.Value);
            Assert.Equal("7", box.Text);
            Assert.Equal(0, changes);
        });

    [Fact]
    public Task ValueChanged_CanRestoreTheOldValueWithoutRaisingAnotherEvent() =>
        ControlTestWindow.RunAsync(window =>
        {
            var box = new NumberBox { Value = 7 };
            int changes = 0;
            box.ValueChanged += (_, e) =>
            {
                if (++changes <= 2)
                {
                    box.Value = e.OldValue;
                }
            };

            box.Value = 10;
            Assert.Equal(1, changes);
            Assert.Equal(7, box.Value);
            Assert.Equal("7", box.Text);
            return Task.CompletedTask;
        });

    private static (ButtonBase Open, Flyout Flyout) CompactParts(NumberBox box) =>
        (
            Part(box, "PART_CompactIncrementDecrementButton"),
            Assert.IsType<Flyout>(box.Template.FindName("PART_CompactIncrementDecrementFlyout", box))
        );

    private static ButtonBase Part(NumberBox box, string name) =>
        Assert.IsAssignableFrom<ButtonBase>(box.Template.FindName(name, box));

    private static void Invoke(ButtonBase button) =>
        Assert
            .IsAssignableFrom<IInvokeProvider>(
                UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)
            )
            .Invoke();

    private static void ReleaseKey(NumberBox box, Key key)
    {
        var args = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(box),
            Environment.TickCount,
            key
        )
        {
            RoutedEvent = Keyboard.PreviewKeyUpEvent,
        };
        box.RaiseEvent(args);
        Assert.True(args.Handled);
    }

    private sealed class ValueSource(double initial = 4)
    {
        public List<double?> Writes { get; } = [];

        public double? Value
        {
            get => Writes.Count == 0 ? initial : Writes[^1];
            set => Writes.Add(value);
        }
    }
}
