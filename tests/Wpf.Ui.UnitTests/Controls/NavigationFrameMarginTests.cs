// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Data;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class NavigationFrameMarginTests
{
    [Fact]
    public Task TitleBar_ReservesSpaceOnlyWhenTheFrameHasNoExplicitMargin() =>
        ControlTestWindow.RunAsync(window =>
        {
            var view = new NavigationView();
            var title = new TitleBar();
            view.TitleBar = title;
            Assert.Equal(new Thickness(0, 50, 0, 0), view.FrameMargin);
            view.TitleBar = null;
            Assert.Equal(default(Thickness), view.FrameMargin);

            var custom = new Thickness(4, 68, 12, 8);
            view.Style = new Style(typeof(NavigationView))
            {
                Setters = { new Setter(NavigationView.FrameMarginProperty, custom) },
            };
            view.TitleBar = title;
            Assert.Equal(custom, view.FrameMargin);
            view.TitleBar = null;
            Assert.Equal(custom, view.FrameMargin);

            view.FrameMargin = default;
            view.TitleBar = title;
            Assert.Equal(default(Thickness), view.FrameMargin);
            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(BindingMode.OneWay)]
    [InlineData(BindingMode.TwoWay)]
    public Task TitleBar_PreservesTheBindingAndItsSource(BindingMode mode) =>
        ControlTestWindow.RunAsync(window =>
        {
            var custom = new Thickness(4, 68, 12, 8);
            var source = new FrameworkElement { Margin = custom };
            var view = new NavigationView();
            view.SetBinding(
                NavigationView.FrameMarginProperty,
                new Binding(nameof(source.Margin)) { Source = source, Mode = mode }
            );

            view.TitleBar = new TitleBar();
            Assert.Equal(custom, source.Margin);
            Assert.Equal(custom, view.FrameMargin);
            view.TitleBar = null;
            Assert.Equal(custom, source.Margin);
            source.Margin = new Thickness(12);
            Assert.Equal(source.Margin, view.FrameMargin);
            return Task.CompletedTask;
        });
}
