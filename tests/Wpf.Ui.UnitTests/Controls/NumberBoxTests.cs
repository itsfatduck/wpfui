// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class NumberBoxTests
{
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

    private sealed class ValueSource
    {
        public List<double?> Writes { get; } = [];

        public double? Value
        {
            get => Writes.Count == 0 ? 4 : Writes[^1];
            set => Writes.Add(value);
        }
    }
}
