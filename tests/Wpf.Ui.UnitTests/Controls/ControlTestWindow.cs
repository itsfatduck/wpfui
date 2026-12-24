// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.IO.Packaging;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Markup;

namespace Wpf.Ui.UnitTests.Controls;

internal static class ControlTestWindow
{
    public static Task RunAsync(Func<Window, Task> test) => RunAsync(test, activate: false);

    public static Task RunWithFocusAsync(Func<Window, Task> test) => RunAsync(test, activate: true);

    public static async Task NextFrameAsync()
    {
        var frame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Render(object? sender, EventArgs args) => frame.TrySetResult();

        CompositionTarget.Rendering += Render;
        try
        {
            await frame.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
        finally
        {
            CompositionTarget.Rendering -= Render;
        }
    }

    private static Task RunAsync(Func<Window, Task> test, bool activate)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            try
            {
                DispatcherOperation<Task> run = dispatcher.InvokeAsync(async () =>
                {
                    try
                    {
                        _ = PackUriHelper.UriSchemePack;
                        var window = new Window
                        {
                            Width = 320,
                            Height = 120,
                            ShowInTaskbar = false,
                            ShowActivated = activate,
                            Opacity = activate ? 1 : 0,
                        };
                        try
                        {
                            window.Resources.MergedDictionaries.Add(new ThemesDictionary());
                            window.Resources.MergedDictionaries.Add(new ControlsDictionary());
                            window.Show();
                            if (activate)
                            {
                                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                                Assert.SkipUnless(
                                    window.IsActive,
                                    "An active desktop is required for keyboard focus."
                                );
                                await test(window).WaitAsync(TimeSpan.FromSeconds(25));
                            }
                            else
                            {
                                await test(window);
                            }
                        }
                        finally
                        {
                            window.Close();
                        }
                    }
                    finally
                    {
                        dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
                    }
                });

                Dispatcher.Run();
                done.SetFromTask(run.Task.Unwrap());
            }
            catch (Exception ex)
            {
                done.TrySetException(ex);
            }
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
    }
}
