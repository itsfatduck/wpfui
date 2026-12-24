// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Markup;
using UiControls = Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class MessageBoxTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Show_CentersOnTheVisibleOwnerInsteadOfItsRestorePosition(bool maximized) =>
        ControlTestWindow.RunAsync(async owner =>
        {
            owner.WindowStyle = WindowStyle.None;
            owner.ResizeMode = ResizeMode.NoResize;
            owner.Left = 54;
            owner.Top = 76;
            owner.Width = 480;
            owner.Height = 320;
            if (maximized)
            {
                owner.WindowState = WindowState.Maximized;
            }

            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            UiControls.MessageBox box = Create(owner);
            if (maximized)
            {
                box.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            Task<UiControls.MessageBoxResult> showing = box.ShowDialogAsync(
                false,
                TestContext.Current.CancellationToken
            );
            try
            {
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Point center = owner.PointToScreen(new Point(owner.ActualWidth / 2, owner.ActualHeight / 2));
                Point dip = PresentationSource
                    .FromVisual(owner)
                    .CompositionTarget.TransformFromDevice.Transform(center);
                Assert.InRange(Math.Abs(box.Left + (box.ActualWidth / 2) - dip.X), 0, 2);
                Assert.InRange(Math.Abs(box.Top + (box.ActualHeight / 2) - dip.Y), 0, 2);
            }
            finally
            {
                ((Window)box).Close();
            }

            Assert.Equal(UiControls.MessageBoxResult.None, await showing);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AutomaticPosition_StaysInsideTheWorkAreaForASmallOwnerAtTheEdge(bool centerScreen) =>
        ControlTestWindow.RunAsync(async owner =>
        {
            Rect work = SystemParameters.WorkArea;
            owner.WindowStyle = WindowStyle.None;
            owner.ResizeMode = ResizeMode.NoResize;
            owner.Width = 100;
            owner.Height = 80;
            owner.Left = work.Right - 105;
            owner.Top = work.Bottom - 85;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            UiControls.MessageBox box = Create(owner);
            box.WindowStartupLocation = centerScreen
                ? WindowStartupLocation.CenterScreen
                : WindowStartupLocation.CenterOwner;
            Task<UiControls.MessageBoxResult> showing = box.ShowDialogAsync(
                false,
                TestContext.Current.CancellationToken
            );
            try
            {
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.InRange(box.Left, work.Left - 1, work.Right - box.ActualWidth + 1);
                Assert.InRange(box.Top, work.Top - 1, work.Bottom - box.ActualHeight + 1);
                if (centerScreen)
                {
                    Assert.InRange(
                        Math.Abs(box.Left - work.Left - ((work.Width - box.ActualWidth) / 2)),
                        0,
                        2
                    );
                    Assert.InRange(
                        Math.Abs(box.Top - work.Top - ((work.Height - box.ActualHeight) / 2)),
                        0,
                        2
                    );
                }
            }
            finally
            {
                ((Window)box).Close();
            }

            await showing;
        });

    [Fact]
    public Task Show_RespectsExplicitManualPosition() =>
        ControlTestWindow.RunAsync(async owner =>
        {
            UiControls.MessageBox box = Create(owner);
            box.WindowStartupLocation = WindowStartupLocation.Manual;
            box.Left = 54;
            box.Top = 92;
            Task<UiControls.MessageBoxResult> showing = box.ShowDialogAsync(
                false,
                TestContext.Current.CancellationToken
            );
            try
            {
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.InRange(Math.Abs(box.Left - 54), 0, 1);
                Assert.InRange(Math.Abs(box.Top - 92), 0, 1);
            }
            finally
            {
                ((Window)box).Close();
            }

            await showing;
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Escape_VetoKeepsTheCallPendingUntilAnotherButtonIsAccepted(bool modal) =>
        ControlTestWindow.RunAsync(async owner =>
        {
            UiControls.MessageBox box = Create(owner);
            int closing = 0;
            int closed = 0;
            box.Closing += (_, e) => e.Cancel = ++closing <= 3;
            box.Closed += (_, _) => closed++;
            Task<UiControls.MessageBoxResult>? showing = null;
            DispatcherOperation drive = owner.Dispatcher.InvokeAsync(
                () =>
                {
                    try
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            _ = AccessKeyManager.ProcessKey(
                                PresentationSource.FromVisual(box),
                                "\x1b",
                                false
                            );
                            Assert.Equal(i + 1, closing);
                            Assert.True(box.IsVisible);
                            Assert.False(showing?.IsCompleted == true);
                        }

                        box.TemplateButtonCommand.Execute(UiControls.MessageBoxButton.Primary);
                    }
                    finally
                    {
                        if (box.IsVisible)
                        {
                            closing = 3;
                            ((Window)box).Close();
                        }
                    }
                },
                DispatcherPriority.ApplicationIdle
            );
            showing = box.ShowDialogAsync(modal, TestContext.Current.CancellationToken);
            await drive;
            Assert.Equal(UiControls.MessageBoxResult.Primary, await showing);
            Assert.Equal(4, closing);
            Assert.Equal(1, closed);
        });

    [Fact]
    public Task Closing_IgnoresNestedButtonAndDiscardsVetoedResult() =>
        ControlTestWindow.RunAsync(async owner =>
        {
            UiControls.MessageBox box = Create(owner);
            int attempts = 0;
            box.Closing += (_, e) =>
            {
                if (++attempts == 1)
                {
                    e.Cancel = true;
                    box.TemplateButtonCommand.Execute(UiControls.MessageBoxButton.Secondary);
                }
            };
            Task<UiControls.MessageBoxResult> showing = box.ShowDialogAsync(
                false,
                TestContext.Current.CancellationToken
            );
            try
            {
                box.TemplateButtonCommand.Execute(UiControls.MessageBoxButton.Primary);
                Assert.True(box.IsVisible);
                Assert.False(showing.IsCompleted);
            }
            finally
            {
                if (box.IsVisible)
                {
                    ((Window)box).Close();
                }
            }

            Assert.Equal(UiControls.MessageBoxResult.None, await showing);
            Assert.Equal(2, attempts);
        });

    [Fact]
    public Task CanceledBeforeShow_NeverOpensTheWindow() =>
        ControlTestWindow.RunAsync(async owner =>
        {
            UiControls.MessageBox box = Create(owner);
            var token = new CancellationToken(canceled: true);
            try
            {
                OperationCanceledException error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () =>
                        box.ShowDialogAsync(false, token)
                );
                Assert.Equal(token, error.CancellationToken);
                Assert.False(box.IsVisible);
            }
            finally
            {
                if (box.IsVisible)
                {
                    ((Window)box).Close();
                }
            }
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Cancellation_DismissesTheOpenWindowAndPreservesTheToken(bool modal) =>
        ControlTestWindow.RunAsync(async owner =>
        {
            using var source = new CancellationTokenSource();
            UiControls.MessageBox box = Create(owner);
            bool requiredCleanup = false;
            DispatcherOperation cancel = owner.Dispatcher.InvokeAsync(
                () =>
                {
                    source.Cancel();
                    _ = owner.Dispatcher.InvokeAsync(
                        () =>
                        {
                            if (box.IsVisible)
                            {
                                requiredCleanup = true;
                                ((Window)box).Close();
                            }
                        },
                        DispatcherPriority.ApplicationIdle
                    );
                },
                DispatcherPriority.ApplicationIdle
            );
            Task<UiControls.MessageBoxResult> showing = box.ShowDialogAsync(modal, source.Token);
            await cancel;
            OperationCanceledException error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                showing
            );
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(source.Token, error.CancellationToken);
            Assert.False(requiredCleanup);
            Assert.False(box.IsVisible);
        });

    [Fact]
    public Task CancellationVeto_AllowsTheNextAcceptedResult() =>
        ControlTestWindow.RunAsync(async owner =>
        {
            using var source = new CancellationTokenSource();
            UiControls.MessageBox box = Create(owner);
            int attempts = 0;
            box.Closing += (_, e) => e.Cancel = ++attempts == 1;
            Task<UiControls.MessageBoxResult> showing = box.ShowDialogAsync(false, source.Token);
            await Task.Run(source.Cancel, TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(1, attempts);
            Assert.True(box.IsVisible);
            Assert.False(showing.IsCompleted);
            box.TemplateButtonCommand.Execute(UiControls.MessageBoxButton.Primary);
            Assert.Equal(UiControls.MessageBoxResult.Primary, await showing);
            Assert.Equal(2, attempts);
        });

    [Fact]
    public Task SecondShow_DoesNotReplaceTheCallCompletedByOwnerClose() =>
        ControlTestWindow.RunAsync(async owner =>
        {
            UiControls.MessageBox box = Create(owner);
            CancellationToken token = TestContext.Current.CancellationToken;
            Task<UiControls.MessageBoxResult> showing = box.ShowDialogAsync(false, token);
            await Assert.ThrowsAsync<InvalidOperationException>(() => box.ShowDialogAsync(false, token));
            Assert.True(box.IsVisible);
            Assert.False(showing.IsCompleted);
            owner.Close();
            Assert.Equal(UiControls.MessageBoxResult.None, await showing);
        });

    private static UiControls.MessageBox Create(Window owner)
    {
        var box = new UiControls.MessageBox
        {
            Owner = owner,
            ShowActivated = false,
            ShowInTaskbar = false,
            Opacity = 0,
            Title = "Example",
            Content = "Test message",
            PrimaryButtonText = "Continue",
            CloseButtonText = "Close",
        };
        box.Resources.MergedDictionaries.Add(new ThemesDictionary());
        box.Resources.MergedDictionaries.Add(new ControlsDictionary());
        return box;
    }
}
