// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public partial class TitleBarTests
{
    private const int WmNcHitTest = 0x0084;
    private const int HtClient = 1;
    private const int HtRight = 11;
    private const int HtTop = 12;
    private const int HtTopRight = 14;
    private const int HtClose = 20;

    [Fact]
    public async Task Closed_DetachesChromeBeforeUnloadedAndDispatcherShutdown()
    {
        await ControlTestWindow.RunAsync(async owner =>
        {
            UiApplication.Current.Resources = owner.Resources;
            (TitleBar liveTitle, ClientAreaBorder liveBorder) = await LoadChromeAsync(owner);
            Window window = CreateOwnedWindow(owner);
            window.Show();
            (TitleBar title, ClientAreaBorder border) = await LoadChromeAsync(window);
            ApplicationTheme original = ApplicationThemeManager.GetAppTheme();
            ApplicationTheme next =
                original == ApplicationTheme.Light ? ApplicationTheme.Dark : ApplicationTheme.Light;
            try
            {
                window.Close();
                ApplicationThemeManager.Apply(next, updateAccent: false);
                Assert.Equal(original, title.ApplicationTheme);
                Assert.Equal(original, border.ApplicationTheme);
                Assert.Equal(next, liveTitle.ApplicationTheme);
                Assert.Equal(next, liveBorder.ApplicationTheme);
            }
            finally
            {
                ApplicationThemeManager.Apply(original, updateAccent: false);
            }
        });

        // ControlTestWindow closes the owner and immediately stops its dispatcher.
        await ControlTestWindow.RunAsync(async window =>
        {
            UiApplication.Current.Resources = window.Resources;
            (TitleBar title, ClientAreaBorder border) = await LoadChromeAsync(window);
            ApplicationTheme original = ApplicationThemeManager.GetAppTheme();
            ApplicationTheme next =
                original == ApplicationTheme.Light ? ApplicationTheme.Dark : ApplicationTheme.Light;
            try
            {
                ApplicationThemeManager.Apply(next, updateAccent: false);
                Assert.Equal(next, title.ApplicationTheme);
                Assert.Equal(next, border.ApplicationTheme);
            }
            finally
            {
                ApplicationThemeManager.Apply(original, updateAccent: false);
            }
        });
    }

    [Fact]
    public Task Chrome_SurvivesCancelledCloseAndFollowsTheNewHostAfterReload() =>
        ControlTestWindow.RunAsync(async owner =>
        {
            Window window = CreateOwnedWindow(owner);
            window.Show();
            (TitleBar title, ClientAreaBorder border) = await LoadChromeAsync(window);
            window.Closing += CancelClose;
            window.Close();
            window.Closing -= CancelClose;
            window.WindowState = WindowState.Maximized;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(title.IsMaximized);
            Assert.Equal(border.WindowChromeNonClientFrameThickness, border.Padding);

            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(title.IsLoaded);
            window.WindowState = WindowState.Normal;
            Assert.True(title.IsMaximized);
            Assert.Equal(border.WindowChromeNonClientFrameThickness, border.Padding);

            owner.Content = border;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(title.IsMaximized);
            Assert.Equal(default, border.Padding);
            window.Close();
            owner.WindowState = WindowState.Maximized;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(title.IsMaximized);
            Assert.Equal(border.WindowChromeNonClientFrameThickness, border.Padding);

            static void CancelClose(object? sender, System.ComponentModel.CancelEventArgs e) =>
                e.Cancel = true;
        });

    private static Window CreateOwnedWindow(Window owner)
    {
        var window = new Window
        {
            Owner = owner,
            Width = 640,
            Height = 320,
            Opacity = 0,
            ShowActivated = false,
            ShowInTaskbar = false,
        };
        window.Resources.MergedDictionaries.Add(owner.Resources);
        return window;
    }

    private static async Task<(TitleBar Title, ClientAreaBorder Border)> LoadChromeAsync(Window window)
    {
        var title = new TitleBar();
        var border = new ClientAreaBorder { Child = title };
        window.Content = border;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.True(title.IsLoaded);
        Assert.True(border.IsLoaded);
        return (title, border);
    }

    [Fact]
    public Task Hover_PreservesTheGlyphWhenTheTitleBarForegroundChanges() =>
        WithTitleBar(
            (_, bar, close) =>
            {
                TitleBarButton minimize = Assert.IsType<TitleBarButton>(
                    bar.Template.FindName("PART_MinimizeButton", bar)
                );
                System.Windows.Shapes.Path glyph = Assert.IsType<System.Windows.Shapes.Path>(
                    minimize.Template.FindName("CanvasPath", minimize)
                );

                Assert.Null(minimize.MouseOverButtonsForeground);
                minimize.Hover();
                Assert.True(minimize.IsHovered);
                bar.ButtonsForeground = Brushes.CadetBlue;
                Assert.Same(Brushes.CadetBlue, glyph.Fill);
                minimize.RemoveHover();

                Assert.NotNull(close.MouseOverButtonsForeground);
                close.Hover();
                Assert.True(close.IsHovered);
                bar.ButtonsForeground = Brushes.Coral;
                Assert.Same(close.MouseOverButtonsForeground, close.RenderButtonsForeground);
                close.RemoveHover();
                Assert.Same(Brushes.Coral, close.RenderButtonsForeground);
            }
        );

    [Fact]
    public Task Hover_TracksChangesToTheHoverBrush() =>
        WithTitleBar(
            (_, bar, _) =>
            {
                TitleBarButton maximize = Assert.IsType<TitleBarButton>(
                    bar.Template.FindName("PART_MaximizeButton", bar)
                );
                maximize.Hover();
                maximize.MouseOverButtonsForeground = Brushes.Gold;
                Assert.Same(Brushes.Gold, maximize.RenderButtonsForeground);
                maximize.MouseOverButtonsForeground = null;
                Assert.Same(maximize.ButtonsForeground, maximize.RenderButtonsForeground);
            }
        );

    [Fact]
    public Task Hover_UsesTheCurrentTitleBarBackgroundAndKeepsTheCloseOverride() =>
        WithTitleBar(
            (_, bar, close) =>
            {
                TitleBarButton minimize = Assert.IsType<TitleBarButton>(
                    bar.Template.FindName("PART_MinimizeButton", bar)
                );
                minimize.Hover();
                bar.ButtonsBackground = Brushes.SlateGray;
                Assert.Same(Brushes.SlateGray, minimize.MouseOverBackground);
                Assert.Same(minimize.MouseOverBackground, minimize.Background);
                minimize.RemoveHover();

                close.Hover();
                bar.ButtonsBackground = Brushes.AliceBlue;
                Assert.NotSame(bar.ButtonsBackground, close.Background);
                Assert.Same(close.MouseOverBackground, close.Background);
            }
        );

    [Fact]
    public Task HitTest_ResizeCornerClearsCloseHover() =>
        WithTitleBar(
            (window, _, close) =>
            {
                Assert.Equal(HtClose, HitTest(window, 20, 16));
                Assert.True(close.IsHovered);
                Assert.Equal(HtTopRight, HitTest(window, 1, 1));
                Assert.False(close.IsHovered);
                Assert.Equal(HtClose, HitTest(window, 20, 16));
            }
        );

    [Fact]
    public Task HitTest_DisabledButtonClearsHoverAndStopsNonClientClicks() =>
        WithTitleBar(
            (window, bar, close) =>
            {
                Assert.Equal(HtClose, HitTest(window, 20, 16));
                Assert.True(close.IsHovered);
                close.IsEnabled = false;
                Assert.False(close.IsHovered);
                Assert.Equal(HtClient, HitTest(window, 20, 16));
                Assert.False(close.IsHovered);
                close.InvokeClick();
                close.IsEnabled = true;
                Assert.Equal(HtClose, HitTest(window, 20, 16));

                TitleBarButton maximize = Assert.IsType<TitleBarButton>(
                    bar.Template.FindName("PART_MaximizeButton", bar)
                );
                maximize.IsEnabled = false;
                Point corner = window.PointToScreen(new Point(window.ActualWidth, 0));
                Point middle = maximize.PointToScreen(
                    new Point(maximize.ActualWidth / 2, maximize.ActualHeight / 2)
                );
                Assert.Equal(
                    HtClient,
                    HitTest(window, (int)(corner.X - middle.X), (int)(middle.Y - corner.Y))
                );
                Assert.False(close.IsHovered);
                Assert.False(maximize.IsHovered);
            }
        );

    [Fact]
    public Task HitTest_UsesCurrentResizeBorderOnEachEdgeAtWindowDpi() =>
        WithTitleBar(
            (window, _, _) =>
            {
                WindowChrome chrome = WindowChrome.GetWindowChrome(window);
                DpiScale dpi = VisualTreeHelper.GetDpi(window);
                int right = (int)Math.Ceiling(6 * dpi.DpiScaleX);
                int top = (int)Math.Ceiling(7 * dpi.DpiScaleY);

                chrome.ResizeBorderThickness = new Thickness(0, 7, 0, 0);
                Assert.Equal(HtTop, HitTest(window, 1, top - 1));
                Assert.Equal(HtClose, HitTest(window, 1, top));

                chrome.ResizeBorderThickness = new Thickness(0, 0, 6, 0);
                Assert.Equal(HtRight, HitTest(window, right, 1));
                Assert.Equal(HtClose, HitTest(window, right + 1, 1));

                chrome.ResizeBorderThickness = default;
                Assert.Equal(HtClose, HitTest(window, 1, 1));
            }
        );

    [Fact]
    public Task HitTest_ResizeCornerHonorsWndProcOverride() =>
        WithTitleBar(
            (window, bar, close) =>
            {
                int calls = 0;
                bar.WndProcInvoked += (_, args) =>
                {
                    if (args.Message == WmNcHitTest)
                    {
                        calls++;
                        args.Handled = true;
                        args.ReturnValue = HtClient;
                    }
                };

                Assert.Equal(HtClient, HitTest(window, 1, 1));
                Assert.Equal(1, calls);
                Assert.False(close.IsHovered);
            }
        );

    [Theory]
    [InlineData(ResizeMode.NoResize, WindowState.Normal)]
    [InlineData(ResizeMode.CanMinimize, WindowState.Normal)]
    [InlineData(ResizeMode.CanResize, WindowState.Maximized)]
    public Task HitTest_NonResizableWindowKeepsCloseButton(ResizeMode mode, WindowState state) =>
        WithTitleBar(
            (window, _, close) =>
            {
                Assert.NotInRange(HitTest(window, 1, 1), 10, 17);
                Assert.Equal(HtClose, HitTest(window, 20, 16));
                Assert.True(close.IsHovered);
            },
            mode,
            state
        );

    private static Task WithTitleBar(
        Action<FluentWindow, TitleBar, TitleBarButton> verify,
        ResizeMode mode = ResizeMode.CanResize,
        WindowState state = WindowState.Normal
    ) =>
        ControlTestWindow.RunAsync(async owner =>
        {
            var bar = new TitleBar();
            var window = new FluentWindow
            {
                Owner = owner,
                Width = 640,
                Height = 320,
                Opacity = 0,
                ShowActivated = false,
                ShowInTaskbar = false,
                ExtendsContentIntoTitleBar = true,
                ResizeMode = mode,
                Content = bar,
            };
            window.Resources.MergedDictionaries.Add(owner.Resources);
            try
            {
                window.Show();
                window.WindowState = state;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                TitleBarButton close = Assert.IsType<TitleBarButton>(
                    bar.Template.FindName("PART_CloseButton", bar)
                );
                verify(window, bar, close);
            }
            finally
            {
                window.Close();
            }
        });

    private static int HitTest(Window window, int fromRight, int fromTop)
    {
        Point corner = window.PointToScreen(new Point(window.ActualWidth, 0));
        int x = (int)Math.Round(corner.X) - fromRight;
        int y = (int)Math.Round(corner.Y) + fromTop;
        nint handle = new WindowInteropHelper(window).Handle;
        return (int)NativeMethods.SendMessage(handle, WmNcHitTest, 0, (y << 16) | (x & 0xffff));
    }

    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial nint SendMessage(nint hwnd, int message, nint wParam, nint lParam);
    }
}
