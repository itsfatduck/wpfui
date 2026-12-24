// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Shell;
using Windows.Win32;
using Windows.Win32.Foundation;
using Edge = System.Windows.Shell.NonClientFrameEdges;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

/// <summary>
/// Provides optional window-resize related hit-testing support for the <see cref="TitleBar"/> control.
/// </summary>
public partial class TitleBar
{
    private DpiScale? _windowDpi;

    private IntPtr GetWindowBorderHitTestResult(IntPtr hwnd, IntPtr lParam)
    {
        if (
            _currentWindow is not { } window
            || !window.CanResize()
            || !PInvoke.GetWindowRect(new HWND(hwnd), out RECT windowRect)
        )
        {
            return (IntPtr)PInvoke.HTNOWHERE;
        }

        // WindowChrome uses DIPs. Non-client messages use screen pixels.
        Thickness border = WindowChrome.GetWindowChrome(window)?.ResizeBorderThickness
            ?? SystemParameters.WindowResizeBorderThickness;
        DpiScale dpi = _windowDpi ??= VisualTreeHelper.GetDpi(window);
        long position = lParam.ToInt64();
        int x = unchecked((short)position);
        int y = unchecked((short)(position >> 16));

        Edge hit = Edge.None;
        if (x < windowRect.left + Math.Ceiling(border.Left * dpi.DpiScaleX))
        {
            hit |= Edge.Left;
        }

        if (x >= windowRect.right - Math.Ceiling(border.Right * dpi.DpiScaleX))
        {
            hit |= Edge.Right;
        }

        if (y < windowRect.top + Math.Ceiling(border.Top * dpi.DpiScaleY))
        {
            hit |= Edge.Top;
        }

        if (y >= windowRect.bottom - Math.Ceiling(border.Bottom * dpi.DpiScaleY))
        {
            hit |= Edge.Bottom;
        }

        return hit switch
        {
            Edge.Top | Edge.Left => (IntPtr)PInvoke.HTTOPLEFT,
            Edge.Top | Edge.Right => (IntPtr)PInvoke.HTTOPRIGHT,
            Edge.Bottom | Edge.Left => (IntPtr)PInvoke.HTBOTTOMLEFT,
            Edge.Bottom | Edge.Right => (IntPtr)PInvoke.HTBOTTOMRIGHT,
            Edge.Top => (IntPtr)PInvoke.HTTOP,
            Edge.Left => (IntPtr)PInvoke.HTLEFT,
            Edge.Bottom => (IntPtr)PInvoke.HTBOTTOM,
            Edge.Right => (IntPtr)PInvoke.HTRIGHT,
            _ => (IntPtr)PInvoke.HTNOWHERE,
        };
    }
}
