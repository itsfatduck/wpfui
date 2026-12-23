// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Wpf.Ui.Controls;

/// <summary>
/// Hosts menu or footer items in a <see cref="NavigationView"/> template while exposing
/// each item's selection, invocation and expansion patterns to UI Automation.
/// </summary>
public sealed class NavigationViewItemsControl : ItemsControl
{
    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() => new MenuPeer(this);

    private sealed class MenuPeer(ItemsControl owner) : ItemsControlAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(ItemsControl);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;

        protected override ItemAutomationPeer CreateItemAutomationPeer(object item) =>
            new ItemPeer(item, this);
    }

    private sealed class ItemPeer(object item, ItemsControlAutomationPeer parent)
        : ItemAutomationPeer(item, parent)
    {
        private AutomationPeer? ContainerPeer =>
            Item is NavigationViewItem element ? UIElementAutomationPeer.CreatePeerForElement(element) : null;

        protected override string GetClassNameCore() => ContainerPeer?.GetClassName() ?? "ItemsControlItem";

        protected override AutomationControlType GetAutomationControlTypeCore() =>
            ContainerPeer?.GetAutomationControlType() ?? AutomationControlType.DataItem;

        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface
                is PatternInterface.SelectionItem
                    or PatternInterface.Invoke
                    or PatternInterface.ExpandCollapse
                ? ContainerPeer?.GetPattern(patternInterface)
                : base.GetPattern(patternInterface);
    }
}
