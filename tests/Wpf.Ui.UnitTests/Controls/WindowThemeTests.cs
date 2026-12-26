// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Markup;

namespace Wpf.Ui.UnitTests.Controls;

public class WindowThemeTests
{
    [Fact]
    public Task Runtime_IgnoresDesignBrushes() =>
        ControlTestWindow.RunAsync(window =>
        {
            var page = new Page { Background = Brushes.Navy, Foreground = Brushes.Gold };

            Design.SetBackground(page, Brushes.Black);
            Design.SetForeground(page, Brushes.White);

            Assert.Same(Brushes.Navy, page.Background);
            Assert.Same(Brushes.Gold, page.Foreground);
            return Task.CompletedTask;
        });

    [Fact]
    public Task Designer_UsesThePreviewBrushes() =>
        ControlTestWindow.RunAsync(_ =>
        {
            var page = new Page();
            System.ComponentModel.DesignerProperties.SetIsInDesignMode(page, true);
            Design.SetBackground(page, Brushes.Black);
            Design.SetForeground(page, Brushes.White);
            Assert.Same(Brushes.Black, page.Background);
            Assert.Same(Brushes.White, page.Foreground);
            return Task.CompletedTask;
        });

    [Fact]
    public Task DefaultWindowStyle_CanBeAppliedAfterHandleCreation() =>
        ControlTestWindow.RunAsync(window =>
        {
            var child = new Window { ShowInTaskbar = false };
            try
            {
                _ = new WindowInteropHelper(child).EnsureHandle();
                child.Style = (Style)window.FindResource("DefaultWindowStyle");

                Assert.False(child.AllowsTransparency);
                return Task.CompletedTask;
            }
            finally
            {
                child.Close();
            }
        });

    [Fact]
    public Task RestoreBackground_KeepsBindingsAndThemeResources() =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.DataContext = Brushes.SteelBlue;
            window.SetBinding(Control.BackgroundProperty, new Binding());
            window.Resources["ApplicationBackgroundBrush"] = Brushes.Sienna;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            WindowBackdrop.RemoveBackdrop(window);

            Assert.Same(Brushes.Sienna, window.Background);
            Assert.True(BindingOperations.IsDataBound(window, Control.BackgroundProperty));
            window.DataContext = Brushes.Coral;
            await Dispatcher.Yield(DispatcherPriority.DataBind);
            Assert.Same(Brushes.Coral, window.Background);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task LeaveHighContrast_RestoresOwnedWindowBackdrop(bool switchBeforeShow) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var child = new Window
            {
                Owner = window,
                ShowActivated = false,
                ShowInTaskbar = false,
                Width = 160,
                Height = 80,
                Background = Brushes.AliceBlue,
            };
            child.Resources["ApplicationBackgroundBrush"] = Brushes.Cornsilk;
            if (switchBeforeShow)
            {
                WindowBackgroundManager.UpdateBackground(
                    window,
                    ApplicationTheme.Dark,
                    WindowBackdropType.Mica
                );
                WindowBackgroundManager.UpdateBackground(
                    window,
                    ApplicationTheme.HighContrast,
                    WindowBackdropType.Mica
                );
            }

            child.Show();
            try
            {
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                if (!switchBeforeShow)
                {
                    WindowBackgroundManager.UpdateBackground(
                        window,
                        ApplicationTheme.HighContrast,
                        WindowBackdropType.Mica
                    );
                }

                Assert.Same(Brushes.Cornsilk, child.Background);
                WindowBackgroundManager.UpdateBackground(
                    window,
                    ApplicationTheme.Light,
                    WindowBackdropType.Mica
                );
                if (WindowBackdrop.IsSupported(WindowBackdropType.Auto))
                {
                    Assert.Same(Brushes.Transparent, window.Background);
                    Assert.Same(Brushes.Transparent, child.Background);
                }
                else
                {
                    Assert.Same(Brushes.Cornsilk, child.Background);
                }
            }
            finally
            {
                child.Close();
            }
        });
}
