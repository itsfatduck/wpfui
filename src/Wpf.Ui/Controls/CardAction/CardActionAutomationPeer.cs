// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Threading;

namespace Wpf.Ui.Controls;

internal class CardActionAutomationPeer : FrameworkElementAutomationPeer, IInvokeProvider
{
    public CardActionAutomationPeer(CardAction owner)
        : base(owner) { }

    protected override string GetClassNameCore()
    {
        return "Button";
    }

    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Button;
    }

    public override object GetPattern(PatternInterface patternInterface)
    {
        if (patternInterface == PatternInterface.Invoke)
        {
            return this;
        }

        return base.GetPattern(patternInterface);
    }

    void IInvokeProvider.Invoke()
    {
        if (!IsEnabled())
        {
            throw new ElementNotEnabledException();
        }

        var card = (CardAction)Owner;
        if (!card.IsLoaded || !card.IsVisible || PresentationSource.FromVisual(card) is not { } source)
        {
            throw new ElementNotAvailableException();
        }

        ICommand? command = card.Command;
        object? parameter = card.CommandParameter;
        IInputElement? target = card.CommandTarget;
        object? context = card.DataContext;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (
                card.IsLoaded
                && card.IsVisible
                && card.IsEnabled
                && PresentationSource.FromVisual(card) == source
                && ReferenceEquals(card.DataContext, context)
                && card.Command == command
                && ReferenceEquals(card.CommandParameter, parameter)
                && ReferenceEquals(card.CommandTarget, target)
            )
            {
                card.AutomationClick();
            }
        });
    }
}
