// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Motion = Wpf.Ui.Controls.Motion;
using UiTreeViewItem = Wpf.Ui.Controls.TreeViewItem;

namespace Wpf.Ui.UnitTests.Controls;

public class TreeViewItemTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Chevron_RespectsInheritedMotionAndStopsWithoutReplay(bool useUiItem) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            TreeViewItem item = useUiItem ? new UiTreeViewItem() : new TreeViewItem();
            item.Header = "Parent";
            item.Items.Add(new TreeViewItem { Header = "Child" });
            window.Content = new TreeView { Items = { item } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            ToggleButton toggle = Assert.IsType<ToggleButton>(item.Template.FindName("Expander", item));
            Grid chevron = Assert.IsAssignableFrom<Grid>(
                toggle.Template.FindName("ChevronContainer", toggle)
            );
            Assert.True(chevron.IsVisible);
            RotateTransform rotation = Assert.IsType<RotateTransform>(chevron.RenderTransform);
            item.IsExpanded = true;
            AssertSettled();
            item.IsExpanded = false;
            AssertSettled();

            foreach (bool expanded in new[] { true, false })
            {
                Motion.SetIsEnabled(window, true);
                await ControlTestWindow.NextFrameAsync();
                AssertSettled();

                item.IsExpanded = expanded;
                Assert.True(rotation.HasAnimatedProperties);
                Assert.Equal(expanded ? 0 : 90, rotation.Angle);
                await ControlTestWindow.NextFrameAsync();
                Motion.SetIsEnabled(window, false);
                AssertSettled();
            }

            void AssertSettled()
            {
                Assert.Equal(item.IsExpanded ? 90 : 0, rotation.Angle);
                Assert.False(rotation.HasAnimatedProperties);
            }
        });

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
