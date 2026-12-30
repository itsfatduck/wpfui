// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Runtime.CompilerServices;
using Wpf.Ui.TaskBar;

namespace Wpf.Ui;

/// <summary>
/// Allows you to manage the animations of the window icon in the taskbar.
/// </summary>
public partial class TaskBarService : ITaskBarService
{
    // The HWND can be reused after a window closes. Only WPF sources have a lifetime we can track.
    private readonly ConditionalWeakTable<HwndSource, StrongBox<TaskBarProgressState>> _progressStates = new();
    private readonly Func<IntPtr, TaskBarProgressState, int?, int, bool> _setProgress;

    /// <summary>
    /// Initializes a new instance of the <see cref="TaskBarService"/> class.
    /// </summary>
    public TaskBarService()
        : this(
            (handle, state, current, total) =>
                current is int value
                    ? TaskBarProgress.SetValue(handle, state, value, total)
                    : TaskBarProgress.SetState(handle, state)
        ) { }

    internal TaskBarService(Func<IntPtr, TaskBarProgressState, int?, int, bool> setProgress)
    {
        _setProgress = setProgress;
    }

    /// <inheritdoc />
    public virtual TaskBarProgressState GetState(IntPtr hWnd)
    {
        return hWnd != IntPtr.Zero
            && HwndSource.FromHwnd(hWnd) is { } source
            && _progressStates.TryGetValue(source, out StrongBox<TaskBarProgressState>? state)
            ? state.Value
            : TaskBarProgressState.None;
    }

    /// <inheritdoc />
    public virtual TaskBarProgressState GetState(Window? window)
    {
        return window is null ? TaskBarProgressState.None : GetState(new WindowInteropHelper(window).Handle);
    }

    /// <inheritdoc />
    public virtual bool SetState(Window? window, TaskBarProgressState taskBarProgressState)
    {
        return WhenLoaded(window, handle => SetState(handle, taskBarProgressState), deferredResult: true);
    }

    /// <inheritdoc />
    public virtual bool SetValue(
        Window? window,
        TaskBarProgressState taskBarProgressState,
        int current,
        int total
    )
    {
        return WhenLoaded(window, handle => SetValue(handle, taskBarProgressState, current, total));
    }

    /// <inheritdoc />
    public virtual bool SetValue(Window? window, int current, int total)
    {
        return WhenLoaded(window, handle => SetValue(handle, current, total));
    }

    /// <inheritdoc />
    public virtual bool SetState(IntPtr hWnd, TaskBarProgressState taskBarProgressState)
    {
        return SetProgress(hWnd, taskBarProgressState, null, 0);
    }

    /// <inheritdoc />
    public virtual bool SetValue(
        IntPtr hWnd,
        TaskBarProgressState taskBarProgressState,
        int current,
        int total
    )
    {
        return SetProgress(hWnd, taskBarProgressState, current, total);
    }

    /// <inheritdoc />
    public virtual bool SetValue(IntPtr hWnd, int current, int total)
    {
        TaskBarProgressState state = GetState(hWnd);
        if (state is not TaskBarProgressState.Paused and not TaskBarProgressState.Error)
        {
            state = TaskBarProgressState.Normal;
        }

        return SetValue(hWnd, state, current, total);
    }

    private bool SetProgress(IntPtr handle, TaskBarProgressState state, int? current, int total)
    {
        if (handle == IntPtr.Zero)
        {
            return false;
        }

        HwndSource? source = HwndSource.FromHwnd(handle);
        if (!_setProgress(handle, state, current, total))
        {
            return false;
        }

        if (source is not null)
        {
            if (state == TaskBarProgressState.None)
            {
                _progressStates.Remove(source);
            }
            else
            {
                _progressStates.GetOrCreateValue(source).Value = state;
            }
        }

        return true;
    }

    private static bool WhenLoaded(Window? window, Func<IntPtr, bool> apply, bool deferredResult = false)
    {
        if (window is null)
        {
            return false;
        }

        if (window.IsLoaded)
        {
            return apply(new WindowInteropHelper(window).Handle);
        }

        window.Loaded += OnLoaded;
        return deferredResult;

        void OnLoaded(object sender, RoutedEventArgs args)
        {
            window.Loaded -= OnLoaded;
            _ = apply(new WindowInteropHelper(window).Handle);
        }
    }
}
