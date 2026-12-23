// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Wpf.Ui.UnitTests.Controls;

public class ComboBoxTests
{
    [Fact]
    public Task DropDown_EndThenEnterSelectsTheLastRow() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            window.UseLayoutRounding = true;
            string[] rows = Enumerable.Range(0, 120).Select(i => $"Item {i}").ToArray();
            var box = new ComboBox { ItemsSource = rows, SelectedIndex = 0 };
            await OpenAsync(window, box);

            foreach (Key key in new[] { Key.End, Key.Enter })
            {
                var args = new KeyEventArgs(
                    Keyboard.PrimaryDevice,
                    PresentationSource.FromVisual(box),
                    Environment.TickCount,
                    key
                )
                {
                    RoutedEvent = Keyboard.KeyDownEvent,
                };
                box.RaiseEvent(args);
                Assert.True(args.Handled);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }

            Assert.False(box.IsDropDownOpen);
            Assert.Same(rows[^1], box.SelectedItem);
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task DropDown_ReachesLastRowWithVirtualizingPanel(bool editable, bool grouped) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Row[] rows = Enumerable.Range(0, 120).Select(i => new Row(i)).ToArray();
            var view = new ListCollectionView(rows);
            var style = new Style(typeof(ComboBox), (Style)window.FindResource("DefaultComboBoxStyle"));
            var panel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
            style.Setters.Add(new Setter(ItemsControl.ItemsPanelProperty, panel));
            style.Setters.Add(new Setter(ScrollViewer.CanContentScrollProperty, true));
            style.Setters.Add(new Setter(VirtualizingPanel.ScrollUnitProperty, ScrollUnit.Pixel));
            var box = new ComboBox
            {
                Style = style,
                IsEditable = editable,
                DisplayMemberPath = nameof(Row.Index),
                ItemsSource = view,
            };
            if (grouped)
            {
                box.GroupStyle.Add(new GroupStyle());
                view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Row.Group)));
            }
            else
            {
                box.SelectedItem = rows[^1];
            }

            ScrollViewer viewer = await OpenAsync(window, box);
            Assert.Equal(grouped, box.IsGrouping);
            Assert.Equal(!grouped, viewer.CanContentScroll);
            if (grouped)
            {
                viewer.ScrollToBottom();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }

            ComboBoxItem[] items = Descendants(viewer).OfType<ComboBoxItem>().ToArray();
            ComboBoxItem last = Assert.Single(items, item => ReferenceEquals(item.Content, rows[^1]));
            if (!grouped)
            {
                Assert.True(last.IsSelected);
                Assert.InRange(items.Length, 1, rows.Length - 1);
            }

            AssertHit(box, viewer, last);
        });

    [Fact]
    public Task DropDown_ScrollingPastSeparatorsKeepsDataRowsEnabled() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var items = Enumerable.Range(0, 120).Select(i => (object)new Row(i)).ToArray();
            items[1] = new Separator();
            items[2] = new Separator();
            items[3] = new Separator();
            var box = new ComboBox { ItemsSource = items };
            ScrollViewer viewer = await OpenAsync(window, box);
            Assert.Contains(Descendants(viewer).OfType<ComboBoxItem>(), item => item.Content is Separator);

            viewer.ScrollToBottom();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ComboBoxItem[] rows = Descendants(viewer)
                .OfType<ComboBoxItem>()
                .Where(item => item.Content is Row)
                .ToArray();
            Assert.All(rows, item => Assert.True(item.IsEnabled));
            AssertHit(box, viewer, Assert.Single(rows, item => ReferenceEquals(item.Content, items[^1])));
        });

    [Fact]
    public Task DropDown_RespectsScrollingSettingsFromDerivedStyle() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var style = new Style(typeof(ComboBox), (Style)window.FindResource("DefaultComboBoxStyle"));
            style.Setters.Add(new Setter(ScrollViewer.CanContentScrollProperty, false));
            style.Setters.Add(
                new Setter(VirtualizingPanel.VirtualizationModeProperty, VirtualizationMode.Standard)
            );
            style.Setters.Add(new Setter(VirtualizingPanel.ScrollUnitProperty, ScrollUnit.Item));
            var box = new ComboBox { Style = style, ItemsSource = Enumerable.Range(0, 30) };
            ScrollViewer viewer = await OpenAsync(window, box);

            Assert.False(viewer.CanContentScroll);
            Assert.Equal(VirtualizationMode.Standard, VirtualizingPanel.GetVirtualizationMode(box));
            Assert.Equal(ScrollUnit.Item, VirtualizingPanel.GetScrollUnit(box));
        });

    private static async Task<ScrollViewer> OpenAsync(Window window, ComboBox box)
    {
        box.MaxDropDownHeight = 180;
        window.Content = box;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Popup popup = Assert.IsType<Popup>(box.Template.FindName("Popup", box));
        if (window.IsActive)
        {
            box.Focus();
        }

        popup.Child.Opacity = 0;
        window.Closed += (_, _) => box.IsDropDownOpen = false;
        box.IsDropDownOpen = true;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.True(popup.IsOpen);
        ScrollViewer viewer = Assert.Single(Descendants(popup.Child).OfType<ScrollViewer>());
        Assert.True(viewer.ScrollableHeight > 0);
        return viewer;
    }

    private static void AssertHit(ComboBox box, ScrollViewer viewer, ComboBoxItem item)
    {
        var center = new Point(item.ActualWidth / 2, item.ActualHeight / 2);
        Point point = item.TranslatePoint(center, viewer);
        DependencyObject hit = Assert.IsAssignableFrom<DependencyObject>(viewer.InputHitTest(point));
        Assert.Same(item, ItemsControl.ContainerFromElement(box, hit));
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (DependencyObject descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    private sealed record Row(int Index)
    {
        public int Group => Index / 20;
    }
}
