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
