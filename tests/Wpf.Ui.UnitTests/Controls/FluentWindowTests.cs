// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Shell;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class FluentWindowTests
{
    [Fact]
    public Task ResizeBorder_FollowsWindowStateAndResizeMode() =>
        WithChrome((window, chrome) =>
        {
            Thickness border = chrome.ResizeBorderThickness;
            Assert.True(border.Bottom > 0);
            window.ResizeMode = ResizeMode.NoResize;
            Assert.Equal(default, chrome.ResizeBorderThickness);
            window.ResizeMode = ResizeMode.CanMinimize;
            Assert.Equal(default, chrome.ResizeBorderThickness);
            window.ResizeMode = ResizeMode.CanResizeWithGrip;
            Assert.Equal(border, chrome.ResizeBorderThickness);
            window.WindowState = WindowState.Maximized;
            Assert.Equal(default, chrome.ResizeBorderThickness);
            window.WindowState = WindowState.Normal;
            Assert.Equal(border, chrome.ResizeBorderThickness);
        });

    [Fact]
    public Task ResizeBorder_RespectsAnExplicitValue() =>
        WithChrome((window, chrome) =>
        {
            chrome.ResizeBorderThickness = new Thickness(9);
            window.ResizeMode = ResizeMode.NoResize;
            Assert.Equal(new Thickness(9), chrome.ResizeBorderThickness);
        });

    [Fact]
    public Task ResizeBorder_RespectsBindingEvenWhenItMatchesTheDefault() =>
        WithChrome((window, chrome) =>
        {
            window.BorderThickness = chrome.ResizeBorderThickness;
            _ = BindingOperations.SetBinding(
                chrome,
                WindowChrome.ResizeBorderThicknessProperty,
                new Binding(nameof(Window.BorderThickness)) { Source = window }
            );
            window.ResizeMode = ResizeMode.NoResize;
            window.BorderThickness = new Thickness(6);
            Assert.Equal(new Thickness(6), chrome.ResizeBorderThickness);
        });

    private static Task WithChrome(Action<FluentWindow, WindowChrome> verify) =>
        ControlTestWindow.RunAsync(owner =>
        {
            var window = new FluentWindow { Owner = owner, ExtendsContentIntoTitleBar = true };
            try
            {
                _ = new WindowInteropHelper(window).EnsureHandle();
                WindowChrome chrome = WindowChrome.GetWindowChrome(window);
                Assert.NotNull(chrome);
                verify(window, chrome);
            }
            finally
            {
                window.Close();
            }

            return Task.CompletedTask;
        });
}
