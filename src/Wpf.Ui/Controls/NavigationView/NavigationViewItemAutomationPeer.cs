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

internal class NavigationViewItemAutomationPeer
    : FrameworkElementAutomationPeer,
        IInvokeProvider,
        IExpandCollapseProvider,
        ISelectionItemProvider
{
    private readonly NavigationViewItem _owner;

    public NavigationViewItemAutomationPeer(NavigationViewItem owner)
        : base(owner)
    {
        _owner = owner;
    }

    protected override string GetClassNameCore()
    {
        return "NavigationItem";
    }

    private bool CanInvoke =>
        _owner.TargetPageType is null && (!_owner.HasMenuItems || _owner.Command is not null);

    protected override AutomationControlType GetAutomationControlTypeCore() =>
        _owner.TargetPageType is not null ? AutomationControlType.TabItem
        : CanInvoke ? AutomationControlType.Button
        : AutomationControlType.MenuItem;

    public override object? GetPattern(PatternInterface patternInterface) =>
        patternInterface switch
        {
            PatternInterface.SelectionItem when _owner.TargetPageType is not null => this,
            PatternInterface.Invoke when CanInvoke => this,
            PatternInterface.ExpandCollapse when _owner.HasMenuItems => this,
            _ => base.GetPattern(patternInterface),
        };

    public ExpandCollapseState ExpandCollapseState =>
        !_owner.HasMenuItems ? ExpandCollapseState.LeafNode
        : _owner.IsExpanded ? ExpandCollapseState.Expanded
        : ExpandCollapseState.Collapsed;

    public void Collapse() => SetExpanded(false);

    public void Expand() => SetExpanded(true);

    private void SetExpanded(bool expanded)
    {
        _ = GetActiveNavigation();
        if (_owner.HasMenuItems && _owner.IsExpanded != expanded)
        {
            _owner.SetCurrentValue(NavigationViewItem.IsExpandedProperty, expanded);
        }
    }

    internal void NotifyExpansion(bool expanded) =>
        RaisePropertyChangedEvent(
            ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
            expanded ? ExpandCollapseState.Collapsed : ExpandCollapseState.Expanded,
            expanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed
        );

    void IInvokeProvider.Invoke()
    {
        NavigationView navigation = GetActiveNavigation();
        if (!CanInvoke)
        {
            throw new ElementNotAvailableException();
        }

        ICommand? command = _owner.Command;
        object? parameter = _owner.CommandParameter;
        IInputElement? target = _owner.CommandTarget;
        object? context = _owner.DataContext;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (
                _owner.IsLoaded
                && _owner.IsMenuElement
                && _owner.IsEnabled
                && CanInvoke
                && NavigationView.GetNavigationParent(_owner) == navigation
                && ReferenceEquals(_owner.DataContext, context)
                && _owner.Command == command
                && ReferenceEquals(_owner.CommandParameter, parameter)
                && ReferenceEquals(_owner.CommandTarget, target)
            )
            {
                _owner.InvokeFromAutomation();
            }
        });
    }

    private NavigationView GetActiveNavigation()
    {
        if (!_owner.IsEnabled)
        {
            throw new ElementNotEnabledException();
        }

        if (
            !_owner.IsLoaded
            || !_owner.IsMenuElement
            || NavigationView.GetNavigationParent(_owner) is not { } navigation
        )
        {
            throw new ElementNotAvailableException();
        }

        return navigation;
    }

    protected override AutomationPeer GetLabeledByCore()
    {
        if (_owner.Content is UIElement element)
        {
            return CreatePeerForElement(element);
        }

        return base.GetLabeledByCore();
    }

    protected override string GetNameCore()
    {
        string result = base.GetNameCore() ?? string.Empty;

        if (result == string.Empty)
        {
            result = AutomationProperties.GetName(_owner);
        }

        if (result == string.Empty && _owner.Content is DependencyObject d)
        {
            result = AutomationProperties.GetName(d);
        }

        if (result == string.Empty && _owner.Content is string s)
        {
            result = s;
        }

        return result;
    }

    void ISelectionItemProvider.AddToSelection()
    {
        NavigationView navigation = GetActiveNavigation();
        if (navigation.SelectedItem is null)
        {
            ((ISelectionItemProvider)this).Select();
        }
        else if (navigation.SelectedItem != _owner)
        {
            throw new InvalidOperationException("NavigationView only supports a single selection.");
        }
    }

    bool ISelectionItemProvider.IsSelected
    {
        get
        {
            if (NavigationView.GetNavigationParent(_owner) is not { } navigationView)
            {
                return false;
            }

            return Equals(navigationView.SelectedItem, _owner);
        }
    }

    IRawElementProviderSimple? ISelectionItemProvider.SelectionContainer
    {
        get
        {
            if (NavigationView.GetNavigationParent(_owner) is not { } navigationView)
            {
                return null;
            }

            if (CreatePeerForElement(navigationView) is { } peer)
            {
                return ProviderFromPeer(peer);
            }

            return null;
        }
    }

    void ISelectionItemProvider.RemoveFromSelection()
    {
        if (GetActiveNavigation().SelectedItem == _owner)
        {
            throw new InvalidOperationException("The current page must remain selected.");
        }
    }

    void ISelectionItemProvider.Select()
    {
        NavigationView navigationView = GetActiveNavigation();
        if (_owner.TargetPageType is null)
        {
            throw new ElementNotAvailableException();
        }

        if (navigationView.SelectedItem != _owner)
        {
            navigationView.OnNavigationViewItemClick(_owner);
        }
    }
}
