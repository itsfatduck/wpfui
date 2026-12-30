// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using Wpf.Ui.Input;

namespace Wpf.Ui.UnitTests.Controls;

public class CardActionAutomationTests
{
    [Fact]
    public Task Invoke_OnlyClicksTheOriginalEnabledCardAfterDispatch() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var calls = new List<object?>();
            var card = new CardAction
            {
                Content = "Drive",
                DataContext = new object(),
                CommandParameter = new object(),
                Command = new RelayCommand<object>(calls.Add),
            };
            int clicks = 0;
            card.Click += (_, _) => clicks++;
            window.Content = card;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(card);
            IInvokeProvider invoke = Assert.IsAssignableFrom<IInvokeProvider>(
                peer.GetPattern(PatternInterface.Invoke)
            );

            async Task ChangeBeforeDispatch(Action change)
            {
                invoke.Invoke();
                change();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.Equal(0, clicks);
                Assert.Empty(calls);
            }

            await ChangeBeforeDispatch(() => card.DataContext = new object());
            await ChangeBeforeDispatch(() => card.CommandParameter = new object());
            await ChangeBeforeDispatch(() => card.Command = new RelayCommand<object>(calls.Add));
            await ChangeBeforeDispatch(() => card.CommandTarget = window);
            await ChangeBeforeDispatch(() => card.IsEnabled = false);
            Assert.Throws<ElementNotEnabledException>(invoke.Invoke);
            card.IsEnabled = true;
            await ChangeBeforeDispatch(() => window.Content = null);
            Assert.Throws<ElementNotAvailableException>(invoke.Invoke);

            window.Content = card;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            invoke.Invoke();
            Assert.Empty(calls);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(1, clicks);
            Assert.Same(card.CommandParameter, Assert.Single(calls));
        });
}
