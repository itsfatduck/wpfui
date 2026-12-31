// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Media;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class VirtualizingWrapPanelTests
{
    [Theory]
    [InlineData(ScrollUnit.Pixel, 640, 200)]
    [InlineData(ScrollUnit.Pixel, 200, 640)]
    [InlineData(ScrollUnit.Item, 640, 200)]
    public Task PagingMovesOneViewportAlongTheRequestedAxis(ScrollUnit unit, double width, double height) =>
        ControlTestWindow.RunAsync(_ =>
        {
            var viewport = new Size(width, height);
            VirtualizingWrapPanel horizontal = MeasurePanel(Orientation.Horizontal, unit, viewport);
            horizontal.PageRight();
            Assert.Equal(width, horizontal.HorizontalOffset);
            Assert.Equal(0, horizontal.VerticalOffset);
            horizontal.PageLeft();
            Assert.Equal(0, horizontal.HorizontalOffset);

            double right = horizontal.ExtentWidth - width;
            horizontal.SetHorizontalOffset(right - 1);
            horizontal.PageRight();
            Assert.Equal(right, horizontal.HorizontalOffset);
            horizontal.PageLeft();
            Assert.Equal(right - width, horizontal.HorizontalOffset);

            VirtualizingWrapPanel vertical = MeasurePanel(Orientation.Vertical, unit, viewport);
            vertical.PageDown();
            Assert.Equal(height, vertical.VerticalOffset);
            Assert.Equal(0, vertical.HorizontalOffset);
            vertical.PageUp();
            Assert.Equal(0, vertical.VerticalOffset);

            double bottom = vertical.ExtentHeight - height;
            vertical.SetVerticalOffset(bottom - 1);
            vertical.PageDown();
            Assert.Equal(bottom, vertical.VerticalOffset);
            vertical.PageUp();
            Assert.Equal(bottom - height, vertical.VerticalOffset);
            return Task.CompletedTask;
        });

    private static VirtualizingWrapPanel MeasurePanel(Orientation orientation, ScrollUnit unit, Size viewport)
    {
        var host = new FrameworkElementFactory(typeof(VirtualizingWrapPanel));
        host.SetValue(Panel.IsItemsHostProperty, true);
        host.SetValue(VirtualizingWrapPanel.OrientationProperty, orientation);
        host.SetValue(VirtualizingWrapPanel.ItemSizeProperty, new Size(100, 100));
        var owner = new ItemsControl
        {
            Template = new ControlTemplate(typeof(ItemsControl)) { VisualTree = host },
            ItemsSource = Enumerable.Range(0, 120),
        };
        VirtualizingPanel.SetScrollUnit(owner, unit);
        owner.Measure(viewport);
        return Assert.IsType<VirtualizingWrapPanel>(VisualTreeHelper.GetChild(owner, 0));
    }
}
