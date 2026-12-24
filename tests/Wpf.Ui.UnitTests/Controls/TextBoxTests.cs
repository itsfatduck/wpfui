// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Data;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class TextBoxTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ReadOnly_PreventsAnAlreadyQueuedClear(bool password) =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var source = new Source();
            TextBox box = password ? new PasswordBox() : new TextBox();
            DependencyProperty property = password ? PasswordBox.PasswordProperty : TextBox.TextProperty;
            box.SetBinding(
                property,
                new Binding(nameof(source.Value))
                {
                    Source = source,
                    Mode = BindingMode.TwoWay,
                    UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
                }
            );
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(box.Focus());
            Button clear = Assert.IsType<Button>(box.Template.FindName("ClearButton", box));
            Assert.True(clear.IsVisible);
            IInvokeProvider invoke = Assert.IsAssignableFrom<IInvokeProvider>(
                UIElementAutomationPeer.CreatePeerForElement(clear).GetPattern(PatternInterface.Invoke)
            );

            invoke.Invoke();
            box.IsReadOnly = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal("test", source.Value);
            Assert.Equal("test", box.GetValue(property));
            Assert.False(clear.IsVisible);

            box.IsReadOnly = false;
            Assert.True(clear.IsVisible);
            invoke.Invoke();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Empty(source.Value);
            Assert.True(BindingOperations.IsDataBound(box, property));
        });

    private sealed class Source
    {
        public string Value { get; set; } = "test";
    }
}
