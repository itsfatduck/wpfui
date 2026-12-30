// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

/* Based on Windows UI Library */

using System.Collections.ObjectModel;
using System.Diagnostics;
using Wpf.Ui.Abstractions;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

/// <content>
/// Defines navigation logic and state management for <see cref="NavigationView"/>.
/// </content>
public partial class NavigationView
{
    protected List<string> Journal { get; } = new(50);

    protected ObservableCollection<INavigationViewItem> NavigationStack { get; } = [];

    private readonly NavigationCache _cache = new();

    // Repeated visits to the same page can have different breadcrumb parents.
    private readonly Dictionary<int, INavigationViewItem[]> _journalParents = [];

    private IServiceProvider? _serviceProvider;

    private INavigationViewPageProvider? _pageService;

    private int _navigationVersion;
    private object? _pendingContent;
    private bool _currentRouteRemoved;

    // Removing a route leaves its page visible. The journal then ends at the previous page.
    private int BackEntryIndex => Journal.Count - (_currentRouteRemoved ? 1 : 2);

    /// <inheritdoc />
    public bool CanGoBack => BackEntryIndex >= 0;

    /// <inheritdoc />
    public void SetPageProviderService(INavigationViewPageProvider navigationViewPageProvider) =>
        _pageService = navigationViewPageProvider;

    /// <inheritdoc />
    public void SetServiceProvider(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

    /// <inheritdoc />
    public virtual bool Navigate(Type pageType, object? dataContext = null)
    {
        if (
            PageTypeNavigationViewsDictionary.TryGetValue(
                pageType,
                out INavigationViewItem? navigationViewItem
            )
        )
        {
            return NavigateInternal(navigationViewItem, dataContext);
        }

        return TryToNavigateWithoutINavigationViewItem(pageType, false, dataContext);
    }

    /// <inheritdoc />
    public virtual bool Navigate(string pageIdOrTargetTag, object? dataContext = null)
    {
        if (
            PageIdOrTargetTagNavigationViewsDictionary.TryGetValue(
                pageIdOrTargetTag,
                out INavigationViewItem? navigationViewItem
            )
        )
        {
            return NavigateInternal(navigationViewItem, dataContext);
        }

        return false;
    }

    /// <inheritdoc />
    public virtual bool NavigateWithHierarchy(Type pageType, object? dataContext = null)
    {
        if (
            PageTypeNavigationViewsDictionary.TryGetValue(
                pageType,
                out INavigationViewItem? navigationViewItem
            )
        )
        {
            return NavigateInternal(navigationViewItem, dataContext, true);
        }

        return TryToNavigateWithoutINavigationViewItem(pageType, true, dataContext);
    }

    /// <inheritdoc />
    public virtual bool ReplaceContent(Type? pageTypeToEmbed)
    {
        if (pageTypeToEmbed == null)
        {
            return false;
        }

        if (_serviceProvider != null)
        {
            return UpdateContent(_serviceProvider.GetService(pageTypeToEmbed));
        }

        if (_pageService == null)
        {
            return false;
        }

        return UpdateContent(_pageService.GetPage(pageTypeToEmbed));
    }

    /// <inheritdoc />
    public virtual bool ReplaceContent(UIElement pageInstanceToEmbed, object? dataContext = null)
    {
        return UpdateContent(pageInstanceToEmbed, dataContext);
    }

    /// <inheritdoc />
    public virtual bool GoForward() => throw new NotImplementedException();

    /// <inheritdoc />
    public virtual bool GoBack()
    {
        if (!CanGoBack)
        {
            return false;
        }

        string itemId = Journal[BackEntryIndex];
        int version = _navigationVersion;
        OnBackRequested();
        return version == _navigationVersion
            && CanGoBack
            && Journal[BackEntryIndex] == itemId
            && PageIdOrTargetTagNavigationViewsDictionary.TryGetValue(itemId, out INavigationViewItem? item)
            && NavigateInternal(item, null, false, true);
    }

    /// <inheritdoc />
    public virtual void ClearJournal()
    {
        Journal.Clear();
        _journalParents.Clear();
        SetCurrentValue(IsBackEnabledProperty, CanGoBack);
    }

    private void RemoveMenuItems(HashSet<INavigationViewItem> removed)
    {
        foreach (INavigationViewItem item in removed)
        {
            item.IsMenuElement = false;
            if (item is NavigationViewItem menuItem)
            {
                menuItem.MenuOwner = null;
                if (menuItem.NavigationViewItemParent is { } parent && !parent.MenuItems.Contains(item))
                {
                    menuItem.NavigationViewItemParent = null;
                }
            }

            if (item.IsActive)
            {
                item.Deactivate(this);
            }
        }

        if (NavigationStack.Count > 0 && removed.Contains(NavigationStack[^1]))
        {
            _currentRouteRemoved = true;
        }

        for (int i = NavigationStack.Count - 1; i >= 0; i--)
        {
            if (removed.Contains(NavigationStack[i]))
            {
                NavigationStack.RemoveAt(i);
            }
        }

        int kept = 0;
        for (int i = 0; i < Journal.Count; i++)
        {
            string id = Journal[i];
            _ = _journalParents.TryGetValue(i, out INavigationViewItem[]? parents);
            _ = _journalParents.Remove(i);
            if (!PageIdOrTargetTagNavigationViewsDictionary.ContainsKey(id))
            {
                continue;
            }

            // When removal brings two visits together, Back must follow the newer one.
            if (kept > 0 && Journal[kept - 1] == id)
            {
                kept--;
                _ = _journalParents.Remove(kept);
            }

            Journal[kept] = id;
            if (parents != null && !parents.Any(removed.Contains))
            {
                _journalParents.Add(kept, parents);
            }

            kept++;
        }

        Journal.RemoveRange(kept, Journal.Count - kept);

        SetCurrentValue(IsBackEnabledProperty, CanGoBack);
        if (PageToNavigationItemDictionary.Values.Any(removed.Contains))
        {
            ReleasePage();
        }

        if (SelectedItem is not null && removed.Contains(SelectedItem))
        {
            ClearSelectedItem();
        }
    }

    private bool TryToNavigateWithoutINavigationViewItem(
        Type pageType,
        bool addToNavigationStack,
        object? dataContext = null
    )
    {
        var navigationViewItem = new NavigationViewItem(pageType);

        if (!NavigateInternal(navigationViewItem, dataContext, addToNavigationStack))
        {
            return false;
        }

        _ = PageTypeNavigationViewsDictionary.TryAdd(pageType, navigationViewItem);
        PageIdOrTargetTagNavigationViewsDictionary.Add(navigationViewItem.Id, navigationViewItem);

        return true;
    }

    private bool NavigateInternal(
        INavigationViewItem viewItem,
        object? dataContext = null,
        bool addToNavigationStack = false,
        bool isBackwardsNavigated = false
    )
    {
        if (!_currentRouteRemoved && NavigationStack.Count > 0 && NavigationStack[^1] == viewItem)
        {
            return false;
        }

        int version = _navigationVersion;
        bool wasMenuItem = viewItem.IsMenuElement;
        object pageInstance = GetNavigationItemInstance(viewItem);

        // A Navigating handler can cancel, redirect or remove the requested menu item.
        if (
            OnNavigating(pageInstance)
            || version != _navigationVersion
            || (wasMenuItem && !viewItem.IsMenuElement)
            || !UpdateContent(pageInstance, dataContext, viewItem)
        )
        {
            System.Diagnostics.Debug.WriteLineIf(EnableDebugMessages, "Navigation canceled");

            return false;
        }

        System.Diagnostics.Debug.WriteLineIf(
            EnableDebugMessages,
            $"DEBUG | {viewItem.Id} - {(string.IsNullOrEmpty(viewItem.TargetPageTag) ? "NO_TAG" : viewItem.TargetPageTag)} - {viewItem.TargetPageType} | NAVIGATED"
        );

        version = _navigationVersion;
        OnNavigated(pageInstance);
        if (version != _navigationVersion)
        {
            return false;
        }

        bool targetRemoved = wasMenuItem && !viewItem.IsMenuElement;
        if (targetRemoved)
        {
            // The frame accepted the page before Navigated removed its route.
            _currentRouteRemoved = true;
            SetCurrentValue(IsBackEnabledProperty, CanGoBack);
            if (!addToNavigationStack && NavigationStack.Count > 0)
            {
                NavigationStack[0].Deactivate(this);
                NavigationStack.Clear();
                if (SelectedItem is not null)
                {
                    ClearSelectedItem();
                }
            }

            return false;
        }

        AddToNavigationStack(viewItem, addToNavigationStack, isBackwardsNavigated);
        AddToJournal(viewItem, isBackwardsNavigated);

        INavigationViewItem? selection = NavigationStack[0].IsMenuElement ? NavigationStack[0] : null;
        if (SelectedItem != selection)
        {
            if (selection is { IsActive: false })
            {
                selection.Activate(this);
            }

            SelectedItem = selection;
            OnSelectionChanged();
        }

        return true;
    }

    private void AddToJournal(INavigationViewItem viewItem, bool isBackwardsNavigated)
    {
        if (isBackwardsNavigated && Journal.Count >= 2 && Journal[^2] == viewItem.Id)
        {
            _ = _journalParents.Remove(Journal.Count - 1);
            Journal.RemoveAt(Journal.Count - 1);
        }
        else if (Journal.Count == 0 || Journal[^1] != viewItem.Id)
        {
            if (NavigationStack.Count > 1)
            {
                _journalParents[Journal.Count] = NavigationStack.Take(NavigationStack.Count - 1).ToArray();
            }

            Journal.Add(viewItem.Id);
        }

        _currentRouteRemoved = false;
        SetCurrentValue(IsBackEnabledProperty, CanGoBack);

        Debug.WriteLineIf(EnableDebugMessages, $"JOURNAL COUNT {Journal.Count}");

        if (Journal.Count > 0)
        {
            Debug.WriteLineIf(EnableDebugMessages, $"JOURNAL LAST ELEMENT {Journal[^1]}");
        }
    }

    private object GetNavigationItemInstance(INavigationViewItem viewItem)
    {
        if (viewItem.TargetPageType is null)
        {
            throw new InvalidOperationException(
                $"The {nameof(viewItem)}.{nameof(viewItem.TargetPageType)} property cannot be null."
            );
        }

        if (_serviceProvider is not null)
        {
            return _serviceProvider.GetService(viewItem.TargetPageType)
                ?? throw new InvalidOperationException(
                    $"{nameof(_serviceProvider)}.{nameof(_serviceProvider.GetService)} returned null for type {viewItem.TargetPageType}."
                );
        }

        if (_pageService is not null)
        {
            return _pageService.GetPage(viewItem.TargetPageType)
                ?? throw new InvalidOperationException(
                    $"{nameof(_pageService)}.{nameof(_pageService.GetPage)} returned null for type {viewItem.TargetPageType}."
                );
        }

        return _cache.Remember(
                viewItem.TargetPageType,
                viewItem.NavigationCacheMode,
                ComputeCachedNavigationInstance
            )
            ?? throw new InvalidOperationException(
                $"Unable to get or create instance of {viewItem.TargetPageType} from cache."
            );

        object? ComputeCachedNavigationInstance() => GetPageInstanceFromCache(viewItem.TargetPageType);
    }

    private object? GetPageInstanceFromCache(Type? targetPageType)
    {
        if (targetPageType is null)
        {
            return default;
        }

        if (_serviceProvider is not null)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Getting {targetPageType} from cache using IServiceProvider."
            );

            return _serviceProvider.GetService(targetPageType)
                ?? throw new InvalidOperationException(
                    $"{nameof(_serviceProvider.GetService)} returned null"
                );
        }

        if (_pageService is not null)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Getting {targetPageType} from cache using INavigationViewPageProvider."
            );

            return _pageService.GetPage(targetPageType)
                ?? throw new InvalidOperationException($"{nameof(_pageService.GetPage)} returned null");
        }

        System.Diagnostics.Debug.WriteLine($"Getting {targetPageType} from cache using reflection.");

        return NavigationViewActivator.CreateInstance(targetPageType)
            ?? throw new InvalidOperationException("Failed to create instance of the page");
    }

    private void ReleasePage()
    {
        // This map routes HeaderContent changes. Page reuse belongs to the page provider or cache.
        foreach ((FrameworkElement page, INavigationViewItem item) in PageToNavigationItemDictionary)
        {
            if (page.ReadLocalValue(NavigationParentProperty) == this)
            {
                page.ClearValue(NavigationParentProperty);
            }

            if (GetHeaderContent(page) is not null)
            {
                UpdateHeader(item, null);
            }
        }

        PageToNavigationItemDictionary.Clear();
    }

    internal void NotifyHeaderContentChanged(FrameworkElement page, object? headerContent)
    {
        if (PageToNavigationItemDictionary.TryGetValue(page, out INavigationViewItem? item))
        {
            UpdateHeader(item, headerContent);
        }
    }

    private void UpdateHeader(INavigationViewItem item, object? header)
    {
        if (item is System.Windows.Controls.ContentControl control)
        {
            if (header is null)
            {
                control.InvalidateProperty(System.Windows.Controls.ContentControl.ContentProperty);
            }
            else
            {
                control.SetCurrentValue(System.Windows.Controls.ContentControl.ContentProperty, header);
            }
        }
        else if (header is not null)
        {
            item.Content = header;
        }

        UpdateBreadcrumbContents();
    }

    private bool UpdateContent(object? content, object? dataContext = null, INavigationViewItem? item = null)
    {
        int version = _navigationVersion;
        if (NavigationViewContentPresenter is null)
        {
            _ = ApplyTemplate();
        }

        if (
            NavigationViewContentPresenter is null
            || !NavigationViewContentPresenter.Navigate(content)
            || version != _navigationVersion
        )
        {
            return false;
        }

        _navigationVersion++;
        _pendingContent = content;
        ReleasePage();
        if (content is FrameworkElement page)
        {
            if (dataContext is not null)
            {
                page.DataContext = dataContext;
            }

            if (item is not null)
            {
                page.SetValue(NavigationParentProperty, this);
                PageToNavigationItemDictionary[page] = item;
                if (GetHeaderContent(page) is { } header)
                {
                    UpdateHeader(item, header);
                }
            }
        }

        return true;
    }

    private void OnNavigationViewContentPresenterNavigated(
        object sender,
        System.Windows.Navigation.NavigationEventArgs e
    )
    {
        if (sender != NavigationViewContentPresenter || e.Navigator != sender)
        {
            return;
        }

        if (ReferenceEquals(e.Content, _pendingContent))
        {
            _pendingContent = null;
        }

        if (NavigationViewContentPresenter.JournalOwnership == System.Windows.Navigation.JournalOwnership.OwnsJournal)
        {
            _ = NavigationViewContentPresenter.RemoveBackEntry();
        }
    }

    private void AddToNavigationStack(
        INavigationViewItem viewItem,
        bool addToNavigationStack,
        bool isBackwardsNavigated
    )
    {
        if (isBackwardsNavigated)
        {
            RecreateNavigationStackFromHistory(viewItem);
        }

        if (addToNavigationStack && !NavigationStack.Contains(viewItem))
        {
            // The breadcrumb advances, but the menu selection belongs to the root.
            if (NavigationStack.Count == 0)
            {
                viewItem.Activate(this);
            }

            NavigationStack.Add(viewItem);
        }

        if (!addToNavigationStack)
        {
            UpdateCurrentNavigationStackItem(viewItem);
        }

        ClearNavigationStack(viewItem);
    }

    private void UpdateCurrentNavigationStackItem(INavigationViewItem viewItem)
    {
        if (NavigationStack.Contains(viewItem))
        {
            return;
        }

        if (NavigationStack.Count == 0)
        {
            viewItem.Activate(this);
            NavigationStack.Add(viewItem);
        }
        else
        {
            ReplaceThirstElementInNavigationStack(viewItem);
        }

        ClearNavigationStack(1);
    }

    private void RecreateNavigationStackFromHistory(INavigationViewItem item)
    {
        int index = BackEntryIndex;
        if (index < 0 || Journal[index] != item.Id)
        {
            return;
        }

        if (NavigationStack.Count > 1)
        {
            ClearNavigationStack(1);
        }

        if (!_journalParents.TryGetValue(index, out INavigationViewItem[]? latestHistory))
        {
            return;
        }

        var startIndex = 0;

        if (NavigationStack.Count > 0)
        {
            startIndex = 1;
            if (NavigationStack[0] != latestHistory[0])
            {
                ReplaceThirstElementInNavigationStack(latestHistory[0]);
            }
        }

        for (int i = startIndex; i < latestHistory.Length; i++)
        {
            AddToNavigationStack(latestHistory[i], true, false);
        }

        AddToNavigationStack(item, true, false);
    }

    private void ClearNavigationStack(int navigationStackItemIndex)
    {
        var navigationStackCount = NavigationStack.Count;
        var length = navigationStackCount - navigationStackItemIndex;

        if (length == 0)
        {
            return;
        }

        for (int j = navigationStackCount - 1; j >= navigationStackCount - length; j--)
        {
            _ = NavigationStack.Remove(NavigationStack[j]);
        }
    }

    private void ClearNavigationStack(INavigationViewItem item)
    {
        var navigationStackCount = NavigationStack.Count;
        if (navigationStackCount <= 1)
        {
            return;
        }

        var index = NavigationStack.IndexOf(item);
        if (index >= navigationStackCount - 1)
        {
            return;
        }

        ClearNavigationStack(++index);
    }

    private void ReplaceThirstElementInNavigationStack(INavigationViewItem newItem)
    {
        NavigationStack[0].Deactivate(this);
        NavigationStack[0] = newItem;
        NavigationStack[0].Activate(this);
    }
}
