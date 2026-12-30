// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Reflection;
using System.Windows.Interop;
using System.Windows.Threading;
using Wpf.Ui.TaskBar;

namespace Wpf.Ui.UnitTests.Controls;

public class TaskBarServiceTests
{
    [Fact]
    public Task WindowAndHandle_ShareOnlySuccessfulWrites() =>
        ControlTestWindow.RunAsync(async window =>
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            IntPtr handle = new WindowInteropHelper(window).Handle;
            var writes = new List<(IntPtr Handle, TaskBarProgressState State, int? Current, int Total)>();
            bool accept = true;
            TaskBarService service = CreateService((target, state, current, total) =>
            {
                writes.Add((target, state, current, total));
                return accept;
            });

            Assert.Equal(TaskBarProgressState.None, service.GetState(handle));
            Assert.True(service.SetState(window, TaskBarProgressState.Paused));
            Assert.Equal(TaskBarProgressState.Paused, service.GetState(handle));
            Assert.True(service.SetValue(handle, 3, 8));
            Assert.Equal((handle, TaskBarProgressState.Paused, (int?)3, 8), writes[^1]);

            Assert.True(service.SetValue(handle, TaskBarProgressState.Error, 4, 8));
            Assert.Equal(TaskBarProgressState.Error, service.GetState(window));
            accept = false;
            Assert.False(service.SetState(handle, TaskBarProgressState.None));
            Assert.False(service.SetValue(window, TaskBarProgressState.Normal, 5, 8));
            Assert.Equal(TaskBarProgressState.Error, service.GetState(handle));

            accept = true;
            Assert.True(service.SetValue(window, 6, 8));
            Assert.Equal((handle, TaskBarProgressState.Error, (int?)6, 8), writes[^1]);
            Assert.True(service.SetState(handle, TaskBarProgressState.None));
            Assert.Equal(TaskBarProgressState.None, service.GetState(window));
            Assert.True(service.SetValue(window, 7, 8));
            Assert.Equal((handle, TaskBarProgressState.Normal, (int?)7, 8), writes[^1]);
            Assert.Equal(TaskBarProgressState.Normal, service.GetState(handle));
        });

    [Theory]
    [InlineData(TaskBarProgressState.Indeterminate)]
    [InlineData((TaskBarProgressState)99)]
    public Task ValueOnlyUpdate_SwitchesToDeterminateProgress(TaskBarProgressState initial) =>
        ControlTestWindow.RunAsync(async window =>
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            IntPtr handle = new WindowInteropHelper(window).Handle;
            var writes = new List<(TaskBarProgressState State, int? Current)>();
            TaskBarService service = CreateService((_, state, current, _) =>
            {
                writes.Add((state, current));
                return true;
            });

            Assert.True(service.SetState(window, initial));
            Assert.Equal(initial, service.GetState(handle));
            Assert.True(service.SetValue(handle, 1, 2));
            Assert.Equal((TaskBarProgressState.Normal, (int?)1), writes[^1]);
            Assert.Equal(TaskBarProgressState.Normal, service.GetState(window));

            Assert.True(service.SetState(handle, initial));
            Assert.Equal(initial, service.GetState(window));
            Assert.True(service.SetValue(window, 2, 2));
            Assert.Equal((TaskBarProgressState.Normal, (int?)2), writes[^1]);
            Assert.Equal(TaskBarProgressState.Normal, service.GetState(handle));
        });

    [Fact]
    public Task DeferredUpdates_ResolveStateOnceAtLoadAndForgetClosedWindows() =>
        ControlTestWindow.RunAsync(async first =>
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var states = new List<TaskBarProgressState>();
            TaskBarService service = CreateService((_, state, _, _) =>
            {
                states.Add(state);
                return state != TaskBarProgressState.Error;
            });
            Assert.True(service.SetValue(first, TaskBarProgressState.Indeterminate, 0, 10));
            var second = new Window { ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
            IntPtr handle;
            try
            {
                Assert.True(service.SetState(second, TaskBarProgressState.Paused));
                Assert.False(service.SetValue(second, TaskBarProgressState.Error, 1, 10));
                Assert.False(service.SetValue(second, 2, 10));
                Assert.Equal(TaskBarProgressState.None, service.GetState(second));
                Assert.Single(states);
                second.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

                handle = new WindowInteropHelper(second).Handle;
                Assert.NotEqual(IntPtr.Zero, handle);
                Assert.Equal(TaskBarProgressState.Paused, service.GetState(handle));
                Assert.Equal(TaskBarProgressState.Indeterminate, service.GetState(first));
                second.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Assert.Equal(
                    new[]
                    {
                        TaskBarProgressState.Indeterminate,
                        TaskBarProgressState.Paused,
                        TaskBarProgressState.Error,
                        TaskBarProgressState.Paused,
                    },
                    states
                );
            }
            finally
            {
                second.Close();
            }

            Assert.Equal(TaskBarProgressState.None, service.GetState(handle));
            Assert.Equal(TaskBarProgressState.Indeterminate, service.GetState(first));
        });

    private static TaskBarService CreateService(Func<IntPtr, TaskBarProgressState, int?, int, bool> write) =>
        Assert.IsType<TaskBarService>(
            Activator.CreateInstance(
                typeof(TaskBarService),
                BindingFlags.Instance | BindingFlags.NonPublic,
                binder: null,
                args: [write],
                culture: null
            )
        );
}
