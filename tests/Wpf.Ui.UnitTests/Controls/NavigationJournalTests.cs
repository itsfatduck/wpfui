// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class NavigationJournalTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public Task RemoveCurrentRoute_BackVisitsEachSurvivingPageAndRestoresTheHierarchy(
        bool visitFourth,
        bool replaceSource
    ) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var root = new NavigationViewItem("Home", typeof(Page));
            var third = new NavigationViewItem("Third", typeof(ThirdPage));
            var fourth = new NavigationViewItem("Fourth", typeof(FourthPage));
            var trail = new BreadcrumbBar();
            var view = new NavigationView
            {
                MenuItems = { root, third, fourth },
                BreadcrumbBar = trail,
                TransitionDuration = 0,
            };
            if (replaceSource)
            {
                view.MenuItemsSource = new[] { root, third, fourth };
            }

            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            NavigationViewContentPresenter frame = Assert.IsType<NavigationViewContentPresenter>(
                view.Template.FindName("PART_NavigationViewContentPresenter", view)
            );
            Assert.True(view.Navigate(typeof(Page)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(view.NavigateWithHierarchy(typeof(UserControl)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(view.Navigate(typeof(ThirdPage)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            if (visitFourth)
            {
                Assert.True(view.Navigate(typeof(FourthPage)));
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }

            NavigationViewItem removed = visitFourth ? fourth : third;
            object current = frame.Content;
            var events = new List<string>();
            bool cancel = true;
            view.BackRequested += (_, _) => events.Add("BackRequested");
            view.Navigating += (_, args) =>
            {
                events.Add("Navigating");
                args.Cancel = cancel;
            };
            view.Navigated += (_, _) => events.Add("Navigated");
            view.SelectionChanged += (_, _) => events.Add("SelectionChanged");
            if (replaceSource)
            {
                view.MenuItemsSource = new[] { root, visitFourth ? third : fourth };
            }
            else
            {
                view.MenuItems.Remove(removed);
            }

            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(removed.IsActive);
            Assert.False(view.Navigate(removed.Id));
            Assert.Equal(["SelectionChanged"], events);
            Assert.Null(view.SelectedItem);
            Assert.Empty(trail.Items);
            Assert.Same(current, frame.Content);
            Assert.True(view.CanGoBack);
            Assert.True(view.IsBackEnabled);

            events.Clear();
            Assert.False(view.GoBack());
            Assert.Equal(["BackRequested", "Navigating"], events);
            Assert.Same(current, frame.Content);
            Assert.True(view.CanGoBack);
            Assert.True(view.IsBackEnabled);
            cancel = false;

            if (visitFourth)
            {
                await BackAsync();
                Assert.IsType<ThirdPage>(frame.Content);
                Assert.Same(third, view.SelectedItem);
                Assert.Single(trail.Items);
            }

            await BackAsync();
            Assert.IsType<UserControl>(frame.Content);
            Assert.Same(root, view.SelectedItem);
            Assert.True(root.IsActive);
            Assert.Equal(2, trail.Items.Count);
            Assert.True(view.CanGoBack);
            Assert.True(view.IsBackEnabled);

            Assert.True(view.GoBack());
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.IsType<Page>(frame.Content);
            Assert.Same(root, view.SelectedItem);
            Assert.Single(trail.Items);
            Assert.False(view.CanGoBack);
            Assert.False(view.IsBackEnabled);
            Assert.False(view.GoBack());

            async Task BackAsync()
            {
                events.Clear();
                Assert.True(view.GoBack());
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.Equal(["BackRequested", "Navigating", "Navigated", "SelectionChanged"], events);
            }
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RemoveCurrentRoute_OnePreviousPageRemainsReachable(bool hierarchical) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var first = new NavigationViewItem("Home", typeof(Page));
            var second = new NavigationViewItem("Second", typeof(UserControl));
            var view = new NavigationView { MenuItems = { first, second }, TransitionDuration = 0 };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(view.Navigate(typeof(Page)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(
                hierarchical
                    ? view.NavigateWithHierarchy(typeof(UserControl))
                    : view.Navigate(typeof(UserControl))
            );
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            view.MenuItems.Remove(second);
            view.IsPaneOpen = false;
            Assert.Equal(hierarchical, first.IsActive);
            Assert.True(view.CanGoBack);
            Assert.True(view.IsBackEnabled);
            Assert.True(view.GoBack());
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(first, view.SelectedItem);
            Assert.True(first.IsActive);
            Assert.False(view.CanGoBack);
            Assert.False(view.IsBackEnabled);
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task RemoveCurrentRoute_RepeatedVisitsRestoreTheirOwnBreadcrumbs(
        bool listed,
        bool lastHierarchical
    ) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var root = new NavigationViewItem("Home", typeof(Page));
            var detail = new NavigationViewItem("Detail", typeof(UserControl));
            var third = new NavigationViewItem("Third", typeof(ThirdPage));
            var fourth = new NavigationViewItem("Fourth", typeof(FourthPage));
            var trail = new BreadcrumbBar();
            var view = new NavigationView
            {
                MenuItems = { root, third, fourth },
                BreadcrumbBar = trail,
                TransitionDuration = 0,
            };
            if (listed)
            {
                view.MenuItems.Add(detail);
            }

            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await VisitAsync<Page>(view);
            await VisitAsync<UserControl>(view, hierarchical: !lastHierarchical);
            await VisitAsync<ThirdPage>(view);
            await VisitAsync<UserControl>(view, hierarchical: lastHierarchical);
            await VisitAsync<FourthPage>(view);

            view.MenuItems.Remove(fourth);
            NavigationViewItem? direct = listed ? detail : null;
            await BackToAsync<UserControl>(view, lastHierarchical ? third : direct);
            Assert.Equal(lastHierarchical ? 2 : 1, trail.Items.Count);
            await BackToAsync<ThirdPage>(view, third);
            await BackToAsync<UserControl>(view, lastHierarchical ? direct : root);
            Assert.Equal(lastHierarchical ? 1 : 2, trail.Items.Count);
            await BackToAsync<Page>(view, root);
            Assert.Single(trail.Items);
            Assert.False(view.CanGoBack);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RemoveCurrentRoute_DuringNavigatedLeavesThePreviousPageReachable(bool useBack) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var first = new NavigationViewItem("First", typeof(Page));
            var second = new NavigationViewItem("Second", typeof(UserControl))
            {
                NavigationCacheMode = NavigationCacheMode.Required,
            };
            var trail = new BreadcrumbBar();
            var view = new NavigationView
            {
                MenuItems = { first, second },
                BreadcrumbBar = trail,
                TransitionDuration = 0,
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await VisitAsync<Page>(view);
            var events = new List<string>();
            view.Navigated += RemoveTarget;
            view.SelectionChanged += (_, _) => events.Add("SelectionChanged");
            Assert.False(view.Navigate(typeof(UserControl)));
            view.Navigated -= RemoveTarget;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            NavigationViewContentPresenter frame = Presenter(view);
            UserControl accepted = Assert.IsType<UserControl>(frame.Content);
            Assert.Equal(["Navigated", "SelectionChanged"], events);
            Assert.Null(view.SelectedItem);
            Assert.False(first.IsActive);
            Assert.Empty(trail.Items);
            Assert.True(view.CanGoBack);
            Assert.True(view.IsBackEnabled);
            if (useBack)
            {
                await BackToAsync<Page>(view, first);
            }
            else
            {
                await VisitAsync<Page>(view);
                Assert.Same(first, view.SelectedItem);
                Assert.IsType<Page>(frame.Content);
            }

            Assert.False(view.CanGoBack);
            view.MenuItems.Add(second);
            await VisitAsync<UserControl>(view);
            Assert.Same(accepted, frame.Content);
            Assert.Same(second, view.SelectedItem);
            await BackToAsync<Page>(view, first);
            Assert.False(view.CanGoBack);

            void RemoveTarget(NavigationView sender, NavigatedEventArgs args)
            {
                events.Add("Navigated");
                Assert.Same(first, sender.SelectedItem);
                sender.MenuItems.Remove(second);
            }
        });

    [Fact]
    public Task RemoveCurrentRoute_BackToAnUnlistedPageClearsThePreviousSelectionOnce() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var root = new NavigationViewItem("Home", typeof(Page));
            var third = new NavigationViewItem("Third", typeof(ThirdPage));
            var fourth = new NavigationViewItem("Fourth", typeof(FourthPage));
            var view = new NavigationView
            {
                MenuItemsSource = new[] { root, third, fourth },
                TransitionDuration = 0,
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await VisitAsync<Page>(view);
            await VisitAsync<UserControl>(view, hierarchical: true);
            await VisitAsync<ThirdPage>(view);
            await VisitAsync<FourthPage>(view);

            view.MenuItemsSource = new[] { third };
            await BackToAsync<ThirdPage>(view, third);
            int changes = 0;
            view.SelectionChanged += (_, _) => changes++;
            await BackToAsync<UserControl>(view, null);
            Assert.Equal(1, changes);
            Assert.False(third.IsActive);
            Assert.False(view.CanGoBack);
        });

    [Fact]
    public Task RemoveCurrentRoute_BackActivatesTheSurvivingMenuRoot() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var root = new NavigationViewItem("Home", typeof(Page));
            var detail = new NavigationViewItem("Detail", typeof(UserControl));
            var third = new NavigationViewItem("Third", typeof(ThirdPage));
            var view = new NavigationView
            {
                MenuItemsSource = new[] { root, detail, third },
                TransitionDuration = 0,
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await VisitAsync<Page>(view);
            await VisitAsync<UserControl>(view, hierarchical: true);
            await VisitAsync<ThirdPage>(view, hierarchical: true);

            view.MenuItemsSource = new[] { detail };
            await BackToAsync<UserControl>(view, detail);
            Assert.False(view.CanGoBack);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RemoveCurrentRoute_UnlistedParentReplacesTheOutgoingMenuRoot(bool listedChild) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var third = new NavigationViewItem("Third", typeof(ThirdPage));
            var fourth = new NavigationViewItem("Fourth", typeof(FourthPage));
            var trail = new BreadcrumbBar();
            var view = new NavigationView
            {
                MenuItems = { third, fourth },
                BreadcrumbBar = trail,
                TransitionDuration = 0,
            };
            var child = new NavigationViewItem("Child", typeof(UserControl));
            if (listedChild)
            {
                view.MenuItems.Add(child);
            }

            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await VisitAsync<Page>(view);
            await VisitAsync<UserControl>(view, hierarchical: true);
            await VisitAsync<ThirdPage>(view);
            await VisitAsync<FourthPage>(view);

            view.MenuItems.Remove(fourth);
            await BackToAsync<ThirdPage>(view, third);
            await BackToAsync<UserControl>(view, null);
            Assert.False(third.IsActive);
            view.IsPaneOpen = true;
            view.IsPaneOpen = false;
            Assert.False(child.IsActive);
            Assert.Equal(2, trail.Items.Count);
            await BackToAsync<Page>(view, null);
            Assert.Single(trail.Items);
            Assert.False(child.IsActive);
        });

    [Fact]
    public Task RemoveRoute_AdjacentVisitsKeepTheNewestBreadcrumbAndEarlierHistory() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var root = new NavigationViewItem("First", typeof(Page));
            var detail = new NavigationViewItem("Detail", typeof(UserControl));
            var other = new NavigationViewItem("Other", typeof(ThirdPage));
            var filter = new NavigationViewItem("Filter", typeof(FourthPage));
            var end = new NavigationViewItem("Last", typeof(FifthPage));
            var trail = new BreadcrumbBar();
            var view = new NavigationView
            {
                MenuItems = { root, detail, other, filter, end },
                BreadcrumbBar = trail,
                TransitionDuration = 0,
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await VisitAsync<Page>(view);
            await VisitAsync<UserControl>(view, hierarchical: true);
            await VisitAsync<ThirdPage>(view);
            await VisitAsync<UserControl>(view, hierarchical: true);
            await VisitAsync<FourthPage>(view);
            await VisitAsync<UserControl>(view);
            await VisitAsync<FifthPage>(view);

            view.MenuItems.Remove(filter);
            await BackToAsync<UserControl>(view, detail);
            Assert.Single(trail.Items);
            await BackToAsync<ThirdPage>(view, other);
            await BackToAsync<UserControl>(view, root);
            Assert.Equal(2, trail.Items.Count);
            await BackToAsync<Page>(view, root);
            Assert.False(view.CanGoBack);
        });

    [Fact]
    public Task RemoveCurrentRoute_RemovedParentDoesNotConsumeAnEarlierVisit() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var root = new NavigationViewItem("Home", typeof(Page));
            var detail = new NavigationViewItem("Detail", typeof(UserControl));
            var third = new NavigationViewItem("Third", typeof(ThirdPage));
            var fourth = new NavigationViewItem("Fourth", typeof(FourthPage));
            var trail = new BreadcrumbBar();
            var view = new NavigationView
            {
                MenuItems = { root, detail, third, fourth },
                BreadcrumbBar = trail,
                TransitionDuration = 0,
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await VisitAsync<Page>(view);
            await VisitAsync<UserControl>(view, hierarchical: true);
            await VisitAsync<ThirdPage>(view);
            await VisitAsync<FourthPage>(view);
            await VisitAsync<UserControl>(view, hierarchical: true);
            await VisitAsync<ThirdPage>(view);

            view.MenuItems.Remove(fourth);
            await BackToAsync<UserControl>(view, detail);
            Assert.Single(trail.Items);
            await BackToAsync<ThirdPage>(view, third);
            await BackToAsync<UserControl>(view, root);
            Assert.Equal(2, trail.Items.Count);
        });

    [Fact]
    public Task RemoveCurrentRoute_VisitingAnotherPagePreservesTheSurvivingHierarchy() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var root = new NavigationViewItem("Home", typeof(Page));
            var detail = new NavigationViewItem("Detail", typeof(UserControl));
            var third = new NavigationViewItem("Third", typeof(ThirdPage));
            var fourth = new NavigationViewItem("Fourth", typeof(FourthPage));
            var trail = new BreadcrumbBar();
            var view = new NavigationView
            {
                MenuItems = { root, detail, third, fourth },
                BreadcrumbBar = trail,
                TransitionDuration = 0,
            };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await VisitAsync<Page>(view);
            await VisitAsync<UserControl>(view, hierarchical: true);
            await VisitAsync<ThirdPage>(view, hierarchical: true);

            view.MenuItems.Remove(third);
            await VisitAsync<FourthPage>(view);
            await BackToAsync<UserControl>(view, root);
            Assert.False(detail.IsActive);
            Assert.Equal(2, trail.Items.Count);
            await BackToAsync<Page>(view, root);
            Assert.Single(trail.Items);
            Assert.False(view.CanGoBack);
            Assert.False(view.IsBackEnabled);
        });

    private static async Task VisitAsync<T>(NavigationView view, bool hierarchical = false)
    {
        Assert.True(hierarchical ? view.NavigateWithHierarchy(typeof(T)) : view.Navigate(typeof(T)));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }

    private static async Task BackToAsync<T>(NavigationView view, NavigationViewItem? selected)
    {
        Assert.True(view.CanGoBack);
        Assert.True(view.IsBackEnabled);
        Assert.True(view.GoBack());
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.IsType<T>(Presenter(view).Content);
        Assert.Same(selected, view.SelectedItem);
        if (selected is not null)
        {
            Assert.True(selected.IsActive);
        }
    }

    private static NavigationViewContentPresenter Presenter(NavigationView view) =>
        Assert.IsType<NavigationViewContentPresenter>(
            view.Template.FindName("PART_NavigationViewContentPresenter", view)
        );

    private sealed class ThirdPage : Page;

    private sealed class FourthPage : Page;

    private sealed class FifthPage : Page;

    [Theory]
    [InlineData("Idle", false)]
    [InlineData(nameof(NavigationView.BackRequested), false)]
    [InlineData(nameof(NavigationView.Navigating), true)]
    [InlineData(nameof(NavigationView.Navigated), true)]
    public Task ClearJournal_DisablesBackAndPreservesTheAcceptedPage(string when, bool movesBack) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var first = new NavigationViewItem("First", typeof(Page))
            {
                NavigationCacheMode = NavigationCacheMode.Required,
            };
            var second = new NavigationViewItem("Second", typeof(UserControl))
            {
                NavigationCacheMode = NavigationCacheMode.Required,
            };
            var view = new NavigationView { MenuItems = { first, second }, TransitionDuration = 0 };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            NavigationViewContentPresenter frame = Assert.IsType<NavigationViewContentPresenter>(
                view.Template.FindName("PART_NavigationViewContentPresenter", view)
            );
            Assert.True(view.Navigate(typeof(Page)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Page firstPage = Assert.IsType<Page>(frame.Content);
            Assert.True(view.Navigate(typeof(UserControl)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            UserControl secondPage = Assert.IsType<UserControl>(frame.Content);
            Assert.True(view.CanGoBack);
            Assert.True(view.IsBackEnabled);

            int clears = 0;
            void Clear()
            {
                clears++;
                view.ClearJournal();
            }

            void ClearOnEvent(NavigationView sender, RoutedEventArgs args)
            {
                if (args.RoutedEvent.Name == when)
                {
                    Clear();
                }
            }

            view.BackRequested += ClearOnEvent;
            view.Navigating += ClearOnEvent;
            view.Navigated += ClearOnEvent;
            if (when == "Idle")
            {
                Clear();
            }

            Assert.Equal(movesBack, view.GoBack());
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            view.BackRequested -= ClearOnEvent;
            view.Navigating -= ClearOnEvent;
            view.Navigated -= ClearOnEvent;

            Assert.Equal(1, clears);
            Assert.False(view.CanGoBack);
            Assert.False(view.IsBackEnabled);
            Assert.False(view.GoBack());
            Assert.Same(movesBack ? first : second, view.SelectedItem);
            Assert.Same(movesBack ? firstPage : secondPage, frame.Content);

            Assert.True(view.Navigate(movesBack ? typeof(UserControl) : typeof(Page)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(movesBack ? second : first, view.SelectedItem);
            Assert.Same(movesBack ? secondPage : firstPage, frame.Content);
            Assert.Equal(movesBack, view.CanGoBack);
            Assert.Equal(view.CanGoBack, view.IsBackEnabled);
        });

    [Fact]
    public Task CanceledNavigation_PreservesTheBackEntryUntilTheNextSuccessfulVisit() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var first = new NavigationViewItem("First", typeof(Page));
            var second = new NavigationViewItem("Second", typeof(UserControl));
            var view = new NavigationView { MenuItems = { first, second }, TransitionDuration = 0 };
            window.Content = view;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(view.Navigate(typeof(Page)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(view.Navigate(typeof(UserControl)));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            bool cancel = true;
            view.Navigating += (_, args) => args.Cancel = cancel;
            Assert.False(view.GoBack());
            Assert.False(view.Navigate(typeof(Page)));
            Assert.Same(second, view.SelectedItem);
            Assert.True(view.CanGoBack);
            Assert.True(view.IsBackEnabled);

            cancel = false;
            Assert.True(view.GoBack());
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(first, view.SelectedItem);
            Assert.False(view.CanGoBack);
            Assert.False(view.IsBackEnabled);
        });
}
