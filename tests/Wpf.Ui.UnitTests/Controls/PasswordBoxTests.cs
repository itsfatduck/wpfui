// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class PasswordBoxTests
{
    [Fact]
    public Task RevealedPassword_FollowsTheSourceWithoutWritingStaleTextBack() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var source = new PasswordSource();
            var box = new PasswordBox();
            box.SetBinding(
                PasswordBox.PasswordProperty,
                new Binding(nameof(PasswordSource.Value)) { Source = source, Mode = BindingMode.TwoWay }
            );
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            box.SetCurrentValue(PasswordBox.IsPasswordRevealedProperty, true);
            Assert.Equal("test", box.Text);
            var changes = 0;
            box.PasswordChanged += (_, _) => changes++;

            source.Replace(string.Empty);
            Assert.Empty(box.Text);
            Assert.Empty(box.Password);
            Assert.Equal(1, changes);

            source.Replace("abc");
            Assert.Equal("abc", box.Text);
            Assert.Equal(0, source.Writes);
            box.Select(1, 1);
            box.SelectedText = "z";
            Assert.Equal("azc", source.Value);
            Assert.Equal(1, source.Writes);

            box.SetCurrentValue(PasswordBox.IsPasswordRevealedProperty, false);
            Assert.Equal("***", box.Text);
            Assert.True(BindingOperations.IsDataBound(box, PasswordBox.PasswordProperty));
            Assert.Equal(3, changes);
        });

    [Fact]
    public Task MaskedEdit_PreservesCaretAndSupportsClearingFromPasswordChanged() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new PasswordBox { Password = "abc" };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            box.Select(1, 1);
            box.SelectedText = "xy";
            Assert.Equal("axyc", box.Password);
            Assert.Equal("****", box.Text);
            Assert.Equal(1, box.SelectionStart);
            Assert.Equal(2, box.SelectionLength);
            box.CaretIndex = 3;

            box.PasswordChanged += (_, _) =>
            {
                if (box.Password.Length > 4)
                {
                    box.Password = string.Empty;
                }
            };
            box.SelectedText = "d";
            Assert.Empty(box.Password);
            Assert.Empty(box.Text);
        });

    [Fact]
    public Task NullPassword_AllowsChangingTheMaskAndTypingAgain() =>
        ControlTestWindow.RunAsync(window =>
        {
            var box = new PasswordBox { Password = "abc" };
            box.SetCurrentValue(PasswordBox.PasswordProperty, null);
            box.PasswordChar = '#';
            Assert.Empty(box.Text);
            box.SelectedText = "x";
            Assert.Equal("#", box.Text);
            Assert.Equal("x", box.Password);
            return Task.CompletedTask;
        });

    [Fact]
    public Task ClearingARevealedPassword_DoesNotLeaveAnUndoableCopy() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new PasswordBox { Password = "abc" };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            box.Select(1, 1);
            box.SelectedText = "xy";
            box.SetCurrentValue(PasswordBox.IsPasswordRevealedProperty, true);
            box.Password = string.Empty;

            Assert.False(box.CanUndo);
            Assert.False(box.CanRedo);
            Assert.Empty(box.Password);
            Assert.Empty(box.Text);
        });

    [Fact]
    public Task MaskedText_DoesNotDependOnCallingTheBasePasswordChangedHook() =>
        ControlTestWindow.RunAsync(window =>
        {
            var box = new DerivedPasswordBox();
            box.SelectedText = "abc";
            Assert.Equal("abc", box.Password);
            Assert.Equal("***", box.Text);
            Assert.Equal(1, box.Changes);
            return Task.CompletedTask;
        });

    private sealed class DerivedPasswordBox : PasswordBox
    {
        public int Changes { get; private set; }

        protected override void OnPasswordChanged() => Changes++;
    }

    private sealed class PasswordSource : INotifyPropertyChanged
    {
        private string _value = "test";

        public event PropertyChangedEventHandler? PropertyChanged;

        public int Writes { get; private set; }

        public string Value
        {
            get => _value;
            set
            {
                Writes++;
                Replace(value);
            }
        }

        public void Replace(string value)
        {
            _value = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        }
    }
}
