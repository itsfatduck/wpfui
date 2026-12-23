// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Threading;
using UiTreeViewItem = Wpf.Ui.Controls.TreeViewItem;

namespace Wpf.Ui.UnitTests.Controls;

public class TreeViewItemTests
{
    [Fact]
    public Task FocusVisualStyle_UpdatesOnStockAndNestedUiItems() =>
        ControlTestWindow.RunAsync(async window =>
        {
            const string key = "DefaultControlFocusVisualStyle";
            var stock = new TreeViewItem { Header = "Stock" };
            var child = new UiTreeViewItem { Header = "Child" };
            var parent = new UiTreeViewItem { Header = "Parent", IsExpanded = true, Items = { child } };
            window.Content = new TreeView { Items = { stock, parent } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Style original = Assert.IsType<Style>(window.FindResource(key));
            TreeViewItem[] items = [stock, parent, child];
            foreach (TreeViewItem item in items)
            {
                Assert.True(item.IsLoaded);
                Assert.Same(original, item.FocusVisualStyle);
            }

            var replacement = new Style(typeof(Control));
            window.Resources[key] = replacement;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.All(items, item => Assert.Same(replacement, item.FocusVisualStyle));
        });
}
