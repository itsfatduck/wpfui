// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class CheckBoxTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task RemoveCheckedBox_UnloadsWindowTemplate(bool initiallyChecked) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new CheckBox { IsChecked = initiallyChecked };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(box.IsLoaded);
            Assert.Same(window.FindResource("DefaultCheckBoxStyle"), box.Style.BasedOn);

            if (!initiallyChecked)
            {
                box.IsChecked = true;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }

            SymbolIcon icon = Assert.IsType<SymbolIcon>(box.Template.FindName("ControlIcon", box));
            Assert.Equal(SymbolRegular.Checkmark48, icon.Symbol);
            Assert.True(icon.IsVisible);

            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.False(box.IsLoaded);
            Assert.False(icon.IsLoaded);
        });

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public Task Indeterminate_ShowsFullDashBeforeFirstCheck(bool? initialState) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new CheckBox { IsThreeState = true, IsChecked = initialState };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            if (initialState == false)
            {
                box.IsChecked = null;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }

            SymbolIcon icon = Assert.IsType<SymbolIcon>(box.Template.FindName("ControlIcon", box));
            Assert.Equal(SymbolRegular.Subtract16, icon.Symbol);
            Assert.True(icon.IsVisible);
            Assert.True(icon.ActualWidth > 0);
            Assert.True(icon.ActualHeight > 0);
            Rect clip = Assert.IsType<RectangleGeometry>(icon.Clip).Rect;
            Assert.Equal(new Rect(icon.RenderSize), clip);
        });

    [Fact]
    public Task Indeterminate_InterruptsCheckmarkAnimationOnNextFrame() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new CheckBox { IsThreeState = true };
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            SymbolIcon icon = Assert.IsType<SymbolIcon>(box.Template.FindName("ControlIcon", box));

            box.IsChecked = true;
            var frame = new TaskCompletionSource<Rect>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnRendering(object? sender, EventArgs args) =>
                frame.TrySetResult(icon.Clip?.Bounds ?? Rect.Empty);

            CompositionTarget.Rendering += OnRendering;
            try
            {
                box.IsChecked = null;
                Rect bounds = await frame.Task.WaitAsync(
                    TimeSpan.FromSeconds(5),
                    TestContext.Current.CancellationToken
                );
                Assert.Equal(SymbolRegular.Subtract16, icon.Symbol);
                Assert.True(icon.ActualWidth > 0);
                Assert.Equal(new Rect(icon.RenderSize), bounds);
            }
            finally
            {
                CompositionTarget.Rendering -= OnRendering;
            }
        });
}
