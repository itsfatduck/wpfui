// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class ListViewTests
{
    [Fact]
    public Task Reload_RefreshesTheViewAndKeepsObservingChanges() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var list = new ListView();
            var header = new TextBlock { Text = "Drive" };
            var grid = new GridView { Columns = { new GridViewColumn { Header = header } } };
            window.Content = list;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(ListViewViewState.Default, list.ViewState);

            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            list.View = grid;
            window.Content = list;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(ListViewViewState.GridView, list.ViewState);
            Assert.True(header.IsLoaded);

            list.View = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(ListViewViewState.Default, list.ViewState);
            Assert.False(header.IsLoaded);

            list.View = grid;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(ListViewViewState.GridView, list.ViewState);
            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            list.View = null;
            window.Content = list;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(ListViewViewState.Default, list.ViewState);
            Assert.Same(window.FindResource("NullViewTemplate"), list.Template);
        });
}
