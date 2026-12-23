// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;

namespace Wpf.Ui.Controls;

internal sealed class NavigationViewAutomationPeer(NavigationView owner)
    : FrameworkElementAutomationPeer(owner),
        ISelectionProvider
{
    public bool CanSelectMultiple => false;

    public bool IsSelectionRequired => ((NavigationView)Owner).SelectedItem is not null;

    protected override string GetClassNameCore() => nameof(NavigationView);

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Tab;

    public override object? GetPattern(PatternInterface patternInterface) =>
        patternInterface == PatternInterface.Selection ? this : base.GetPattern(patternInterface);

    public IRawElementProviderSimple[] GetSelection()
    {
        if (
            ((NavigationView)Owner).SelectedItem is UIElement item
            && CreatePeerForElement(item) is { } peer
            && ProviderFromPeer(peer.EventsSource ?? peer) is { } provider
        )
        {
            return [provider];
        }

        return [];
    }

    internal void NotifySelection(INavigationViewItem? previous, INavigationViewItem? current)
    {
        if (previous is null || current is null)
        {
            RaisePropertyChangedEvent(
                SelectionPatternIdentifiers.IsSelectionRequiredProperty,
                previous is not null,
                current is not null
            );
        }

        if (previous is NavigationViewItem oldItem && FromElement(oldItem) is { } oldPeer)
        {
            oldPeer.RaisePropertyChangedEvent(
                SelectionItemPatternIdentifiers.IsSelectedProperty,
                true,
                false
            );
            if (current is null)
            {
                oldPeer.RaiseAutomationEvent(
                    AutomationEvents.SelectionItemPatternOnElementRemovedFromSelection
                );
            }
        }

        if (current is NavigationViewItem newItem && FromElement(newItem) is { } newPeer)
        {
            newPeer.RaisePropertyChangedEvent(
                SelectionItemPatternIdentifiers.IsSelectedProperty,
                false,
                true
            );
            newPeer.RaiseAutomationEvent(AutomationEvents.SelectionItemPatternOnElementSelected);
        }
    }
}
