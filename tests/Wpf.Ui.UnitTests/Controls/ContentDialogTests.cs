// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Reflection;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class ContentDialogTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task Replacement_CompletesDisplacedCallsWithoutAnIntermediateClose(bool legacy, bool loadFirst) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            var sibling = new Border();
            window.Content = new Grid { Children = { sibling, host } };
            var key = new KeyBinding(ApplicationCommands.Open, Key.O, ModifierKeys.Control);
            var command = new CommandBinding(ApplicationCommands.Open);
            window.InputBindings.Add(key);
            window.CommandBindings.Add(command);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            ContentDialog first = CreateDialog(host);
            ContentDialog second = CreateDialog(host);
            ContentDialog last = CreateDialog(host);
            var closed = new List<ContentDialogResult>();
            var closing = 0;
            var unlocked = 0;
            first.Closing += (_, e) =>
            {
                closing++;
                e.Cancel = true;
            };
            first.Closed += (_, e) => closed.Add(e.Result);
            sibling.IsEnabledChanged += (_, e) => unlocked += (bool)e.NewValue ? 1 : 0;
            using var source = new CancellationTokenSource();
            Task<ContentDialogResult> a = first.ShowAsync(source.Token);
            if (loadFirst)
            {
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }

            Assert.Equal(loadFirst, first.IsLoaded);
            Task<ContentDialogResult> b = second.ShowAsync(TestContext.Current.CancellationToken);
            Task<ContentDialogResult> c = last.ShowAsync(TestContext.Current.CancellationToken);
            source.Cancel();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.True(a.IsCompletedSuccessfully);
            Assert.True(b.IsCompletedSuccessfully);
            Assert.Equal(ContentDialogResult.None, await a);
            Assert.Equal(ContentDialogResult.None, await b);
            Assert.Equal(0, closing);
            Assert.Equal([ContentDialogResult.None], closed);
            Assert.Same(last, host.GetValue(ContentPresenter.ContentProperty));
            Assert.True(last.IsLoaded);
            Assert.False(c.IsCompleted);
            Assert.Equal(0, unlocked);
            Assert.False(sibling.IsEnabled);
            Assert.Empty(window.InputBindings);
            Assert.Empty(window.CommandBindings);

            last.TemplateButtonCommand.Execute(ContentDialogButton.Primary);
            Assert.Equal(ContentDialogResult.Primary, await c);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(sibling.IsEnabled);
            Assert.Equal(1, unlocked);
            Assert.Same(key, Assert.Single(window.InputBindings.Cast<InputBinding>()));
            Assert.Same(command, Assert.Single(window.CommandBindings.Cast<CommandBinding>()));
        });

    [Fact]
    public Task ShowAsync_RejectsOverlapUntilCleanup_ThenAllowsReuseFromClosed() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var host = new ContentDialogHost();
            window.Content = host;
            var service = new ContentDialogService();
            service.SetDialogHost(host);
            using var original = new CancellationTokenSource();
            using var rejected = new CancellationTokenSource();
            var dialog = new ContentDialog(host);
            Task<ContentDialogResult>? reopened = null;
            var closed = new List<ContentDialogResult>();
            dialog.Closed += (_, e) =>
            {
                closed.Add(e.Result);
                reopened ??= service.ShowAsync(dialog, TestContext.Current.CancellationToken);
            };

            Task<ContentDialogResult> first = service.ShowAsync(dialog, original.Token);
            Assert.Throws<InvalidOperationException>(() =>
            {
                _ = service.ShowAsync(dialog, rejected.Token);
            });
            Task<ContentDialogResult> duplicate = dialog.ShowAsync(rejected.Token);
            Assert.True(duplicate.IsFaulted);
            await Assert.ThrowsAsync<InvalidOperationException>(() => duplicate);
            rejected.Cancel();
            Assert.False(first.IsCompleted);
            dialog.Hide(ContentDialogResult.Primary);
            Task<ContentDialogResult> early = dialog.ShowAsync(TestContext.Current.CancellationToken);
            Assert.True(early.IsFaulted);
            await Assert.ThrowsAsync<InvalidOperationException>(() => early);
            Assert.Equal(ContentDialogResult.Primary, await first);
            Assert.NotNull(reopened);
            original.Cancel();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(dialog, host.Content);
            Assert.False(reopened.IsCompleted);
            dialog.Hide();
            Assert.Equal(ContentDialogResult.None, await reopened);
            Assert.Equal([ContentDialogResult.Primary, ContentDialogResult.None], closed);
            Assert.Null(host.Content);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Hide_OnlyRaisesClosingForLiveNonReentrantAttempts(bool legacy) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            window.Content = host;
            ContentDialog dialog = CreateDialog(host);
            var attempts = new List<ContentDialogResult>();
            var closed = new List<ContentDialogResult>();
            dialog.Closing += (_, e) =>
            {
                attempts.Add(e.Result);
                if (attempts.Count == 1)
                {
                    e.Cancel = true;
                    dialog.Hide(ContentDialogResult.Secondary);
                }
            };
            dialog.Closed += (_, e) => closed.Add(e.Result);
            dialog.Hide();
            Assert.Empty(attempts);
            Task<ContentDialogResult> task = dialog.ShowAsync(TestContext.Current.CancellationToken);
            dialog.Hide();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(task.IsCompleted);

            dialog.Hide(ContentDialogResult.Primary);
            dialog.Hide(ContentDialogResult.Secondary);
            Assert.Equal(ContentDialogResult.Primary, await task);
            dialog.Hide();
            Assert.Equal([ContentDialogResult.None, ContentDialogResult.Primary], attempts);
            Assert.Equal([ContentDialogResult.Primary], closed);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Cancellation_DoesNotTakeTheHostOrChangeAnAcceptedResult(bool legacy) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            window.Content = host;
            ContentDialog dialog = CreateDialog(host);
            ContentDialog other = CreateDialog(host);
            var closes = 0;
            other.Closed += (_, _) => closes++;
            using var source = new CancellationTokenSource();
            Task<ContentDialogResult> current = dialog.ShowAsync(source.Token);
            var canceled = new CancellationToken(canceled: true);
            Task<ContentDialogResult> skipped = other.ShowAsync(canceled);
            OperationCanceledException error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => skipped);
            Assert.Equal(canceled, error.CancellationToken);
            Assert.True(skipped.IsCanceled);
            Assert.Equal(0, closes);
            Assert.Same(dialog, host.GetValue(ContentPresenter.ContentProperty));
            dialog.Hide(ContentDialogResult.Secondary);
            source.Cancel();
            Assert.Equal(ContentDialogResult.Secondary, await current);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task WorkerCancellation_PropagatesItsTokenAndReleasesTheHost(bool legacy) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            window.Content = host;
            ContentDialog dialog = CreateDialog(host);
            var closing = 0;
            var closed = new List<ContentDialogResult>();
            dialog.Closing += (_, _) => closing++;
            dialog.Closed += (_, e) => closed.Add(e.Result);
            using var source = new CancellationTokenSource();
            Task<ContentDialogResult> task = dialog.ShowAsync(source.Token);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(dialog.IsLoaded);
            await Task.Run(source.Cancel, TestContext.Current.CancellationToken);
            dialog.Hide(ContentDialogResult.Primary);
            OperationCanceledException error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
            Assert.Equal(source.Token, error.CancellationToken);
            Assert.True(task.IsCanceled);
            Assert.Equal(0, closing);
            Assert.Equal([ContentDialogResult.None], closed);
            Assert.Null(host.GetValue(ContentPresenter.ContentProperty));
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task RemovingContentBeforeLoad_CompletesOnlyTheDisplacedCall(bool legacy, bool replace) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            window.Content = host;
            ContentDialog dialog = CreateDialog(host);
            Task<ContentDialogResult> task = dialog.ShowAsync(TestContext.Current.CancellationToken);
            Assert.False(dialog.IsLoaded);
            object? content = replace ? new Border() : null;
            host.SetValue(ContentPresenter.ContentProperty, content);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(task.IsCompletedSuccessfully);
            Assert.Equal(ContentDialogResult.None, await task);
            Assert.Same(content, host.GetValue(ContentPresenter.ContentProperty));
            host.ClearValue(ContentPresenter.ContentProperty);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DetachAndReattach_PreservesCallUntilWindowCloses(bool legacy) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            var sibling = new Border();
            var panel = new Grid { Children = { sibling, host } };
            window.Content = panel;
            var binding = new CommandBinding(ApplicationCommands.Save);
            window.CommandBindings.Add(binding);
            ContentDialog dialog = CreateDialog(host);
            Task<ContentDialogResult> task = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(dialog.IsLoaded);
            Assert.False(sibling.IsEnabled);
            Assert.Empty(window.CommandBindings);

            panel.Children.Remove(host);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(dialog.IsLoaded);
            Assert.False(task.IsCompleted);
            Assert.True(sibling.IsEnabled);
            Assert.Same(binding, Assert.Single(window.CommandBindings.Cast<CommandBinding>()));
            Assert.Null(ContentDialogHost.GetForWindow(window));

            panel.Children.Add(host);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(dialog.IsLoaded);
            Assert.False(task.IsCompleted);
            Assert.False(sibling.IsEnabled);
            Assert.Empty(window.CommandBindings);
            window.Close();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(task.IsCompletedSuccessfully);
            Assert.Equal(ContentDialogResult.None, await task);
            Assert.True(sibling.IsEnabled);
            Assert.Same(binding, Assert.Single(window.CommandBindings.Cast<CommandBinding>()));
            Assert.Null(host.GetValue(ContentPresenter.ContentProperty));
        });

    [Fact]
    public Task ClosingHandler_CanReplaceTheDialogWithoutConfirmingTheOriginal() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var host = new ContentDialogHost();
            window.Content = host;
            var dialog = new ContentDialog(host);
            var other = new ContentDialog(host);
            Task<ContentDialogResult>? next = null;
            dialog.Closing += (_, _) => next = other.ShowAsync(TestContext.Current.CancellationToken);
            Task<ContentDialogResult> task = dialog.ShowAsync(TestContext.Current.CancellationToken);
            dialog.Hide(ContentDialogResult.Primary);
            Assert.Equal(ContentDialogResult.None, await task);
            Assert.Same(other, host.Content);
            Assert.NotNull(next);
            other.Hide();
            Assert.Equal(ContentDialogResult.None, await next);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task HandlerFailure_IsObservableAndTheDialogCanBeReused(bool failClosing) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var host = new ContentDialogHost();
            window.Content = host;
            var dialog = new ContentDialog(host);
            var failure = new InvalidOperationException("handler");
            bool fail = true;
            dialog.Closing += (_, _) =>
            {
                if (fail && failClosing)
                {
                    throw failure;
                }
            };
            dialog.Closed += (_, _) =>
            {
                if (fail && !failClosing)
                {
                    throw failure;
                }
            };

            Task<ContentDialogResult> task = dialog.ShowAsync(TestContext.Current.CancellationToken);
            if (failClosing)
            {
                TargetInvocationException error = Assert.Throws<TargetInvocationException>(() => dialog.Hide());
                Assert.Same(failure, error.InnerException);
            }
            else
            {
                dialog.Hide();
            }

            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(task.IsFaulted);
            TargetInvocationException fault = await Assert.ThrowsAsync<TargetInvocationException>(() => task);
            Assert.Same(failure, fault.InnerException);
            Assert.Null(host.Content);
            fail = false;
            Task<ContentDialogResult> next = dialog.ShowAsync(TestContext.Current.CancellationToken);
            dialog.Hide();
            Assert.Equal(ContentDialogResult.None, await next);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ImmediateReopen_KeepsInputBlockedUntilTheFinalClose(bool legacy) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            var sibling = new Border();
            window.Content = new Grid { Children = { sibling, host } };
            var binding = new CommandBinding(ApplicationCommands.Save);
            window.CommandBindings.Add(binding);
            ContentDialog dialog = CreateDialog(host);
            ContentDialog next = CreateDialog(host);
            int releases = 0;
            sibling.IsEnabledChanged += (_, e) => releases += (bool)e.NewValue ? 1 : 0;
            Task<ContentDialogResult> first = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(dialog.IsLoaded);

            // Resume at the caller's normal priority so the handoff precedes the queued Input callback.
            await Dispatcher.Yield(DispatcherPriority.Normal);
            bool inputRan = false;
            _ = window.Dispatcher.InvokeAsync(() => inputRan = true, DispatcherPriority.Input);
            dialog.Hide();
            await first;
            Assert.False(inputRan);
            Task<ContentDialogResult> second = next.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.True(next.IsLoaded);
            Assert.Empty(window.CommandBindings);
            Assert.Equal(0, releases);
            next.Hide();
            await second;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(1, releases);
            Assert.Same(binding, Assert.Single(window.CommandBindings.Cast<CommandBinding>()));
        });

    [Fact]
    public Task Service_RejectsTheWrongHostWithoutDisplacingAnOpenDialog() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var host = new ContentDialogHost();
            window.Content = host;
            var service = new ContentDialogService();
            service.SetDialogHost(host);
            var current = new ContentDialog(host);
            var wrong = new ContentDialog(new ContentDialogHost());
            Task<ContentDialogResult> task = service.ShowAsync(current, TestContext.Current.CancellationToken);
            Assert.Throws<InvalidOperationException>(() =>
            {
                _ = service.ShowAsync(wrong, TestContext.Current.CancellationToken);
            });
            Assert.Same(current, host.Content);
            current.Hide();
            Assert.Equal(ContentDialogResult.None, await task);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ReplacingTheHost_KeepsTheNewDialogsInputIsolated(bool legacy) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement first = CreateHost(legacy);
            FrameworkElement second = CreateHost(legacy);
            var sibling = new Border();
            var panel = new Grid { Children = { sibling, first } };
            window.Content = panel;
            var binding = new CommandBinding(ApplicationCommands.Open);
            window.CommandBindings.Add(binding);
            ContentDialog dialog = CreateDialog(first);
            ContentDialog next = CreateDialog(second);
            Task<ContentDialogResult>? reopened = null;
            int releases = 0;
            sibling.IsEnabledChanged += (_, e) => releases += (bool)e.NewValue ? 1 : 0;
            dialog.Closed += (_, _) =>
            {
                panel.Children.Remove(first);
                panel.Children.Add(second);
                reopened = next.ShowAsync(TestContext.Current.CancellationToken);
            };

            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            dialog.Hide();
            await showing;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.NotNull(reopened);
            Assert.True(next.IsLoaded);
            Assert.False(sibling.IsEnabled);
            Assert.Empty(window.CommandBindings);
            Assert.Equal(0, releases);

            next.Hide();
            await reopened;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(1, releases);
            Assert.Same(binding, Assert.Single(window.CommandBindings.Cast<CommandBinding>()));
        });

    [Fact]
    public Task ReassigningLegacyHost_ReleasesTheIdlePresenterWithoutBreakingItsNextDialog() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var presenter = new ContentPresenter();
            var sibling = new Border();
            window.Content = new Grid { Children = { sibling, presenter } };
            ContentDialogHostBehavior.SetIsDisableSiblingsEnabled(presenter, true);
            ContentDialog first = CreateDialog(presenter);
            ContentDialog prepared = CreateDialog(presenter);
            PropertyInfo? property = typeof(ContentDialog).GetProperty("DialogHost");
            Assert.NotNull(property);
            property.SetValue(first, new ContentPresenter());

            presenter.Content = new Border();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(sibling.IsEnabled);
            presenter.Content = null;

            Task<ContentDialogResult> task = prepared.ShowAsync(TestContext.Current.CancellationToken);
            Assert.False(sibling.IsEnabled);
            presenter.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(task.IsCompletedSuccessfully);
            Assert.Equal(ContentDialogResult.None, await task);
            Assert.True(sibling.IsEnabled);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ButtonCommand_IgnoresReentryAndLateClicksButAllowsRetry(bool legacy) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            window.Content = host;
            ContentDialog dialog = CreateDialog(host);
            int clicks = 0;
            int attempts = 0;
            dialog.ButtonClicked += (_, _) =>
            {
                if (++clicks == 1)
                {
                    dialog.TemplateButtonCommand.Execute(ContentDialogButton.Secondary);
                }
            };
            dialog.Closing += (_, e) =>
            {
                e.Cancel = ++attempts == 1;
                if (attempts == 2)
                {
                    dialog.TemplateButtonCommand.Execute(ContentDialogButton.Close);
                }
            };

            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            dialog.TemplateButtonCommand.Execute(ContentDialogButton.Primary);
            Assert.Equal(1, clicks);
            Assert.Equal(1, attempts);
            Assert.False(showing.IsCompleted);
            dialog.TemplateButtonCommand.Execute(ContentDialogButton.Primary);
            dialog.TemplateButtonCommand.Execute(ContentDialogButton.Close);
            Assert.Equal(ContentDialogResult.Primary, await showing);
            dialog.TemplateButtonCommand.Execute(ContentDialogButton.Close);
            Assert.Equal(2, clicks);
            Assert.Equal(2, attempts);
        });

    [Fact]
    public Task OpenMotion_RespectsAnExistingTemplateTransform() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var host = new ContentDialogHost();
            window.Content = host;
            var dialog = new ContentDialog(host)
            {
                Style = (Style)window.FindResource(typeof(ContentDialog)),
            };
            dialog.ApplyTemplate();
            var surface = (Border)dialog.Template.FindName("DialogSurface", dialog);
            var transform = new ScaleTransform(1.1, 1.1);
            surface.SetBinding(UIElement.RenderTransformProperty, new Binding { Source = transform });

            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(transform, surface.RenderTransform);
            Motion.SetIsEnabled(window, false);
            dialog.Hide();
            await showing;
            Assert.True(BindingOperations.IsDataBound(surface, UIElement.RenderTransformProperty));
        });

    [Fact]
    public Task OpenMotion_PreservesCustomSurfaceAnimation() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var host = new ContentDialogHost();
            window.Content = host;
            var dialog = new ContentDialog(host)
            {
                Template = (ControlTemplate)XamlReader.Parse(
                    """
                    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                     xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                        <Border x:Name="DialogSurface" />
                    </ControlTemplate>
                    """
                ),
            };
            dialog.ApplyTemplate();
            var surface = (Border)dialog.Template.FindName("DialogSurface", dialog);
            surface.BeginAnimation(
                UIElement.OpacityProperty,
                new DoubleAnimation(0.7, 0.7, TimeSpan.FromSeconds(1))
            );
            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0.7, surface.Opacity);
            Motion.SetIsEnabled(window, false);
            Assert.Equal(0.7, surface.Opacity);
            dialog.Hide();
            await showing;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0.7, surface.Opacity);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task OpenMotion_ScalesOnlyTheFrameAndLeavesTheCallerTransformAlone(bool legacy) =>
        ControlTestWindow.RunAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            window.Content = host;
            ContentDialog dialog = CreateDialog(host);
            dialog.Title = "Open";
            dialog.CloseButtonText = "Close";
            var transform = new TranslateTransform(1, 2);
            dialog.RenderTransform = transform;
            Size initialTextSize = default;
            Matrix initialFrame = default;
            double? initialOpacity = null;
            bool shadowOnBackground = false;
            dialog.Opened += (_, _) =>
            {
                var surface = (Border)dialog.Template.FindName("DialogSurface", dialog);
                var background = (Border)dialog.Template.FindName("DialogBackground", dialog);
                var title = (ContentPresenter)dialog.Template.FindName("TitleContentPresenter", dialog);
                initialTextSize = title.TransformToAncestor(dialog).TransformBounds(new Rect(0, 0, 10, 10)).Size;
                initialFrame = background.RenderTransform.Value;
                initialOpacity = (dialog.Template.FindName("DialogFadeLayer", dialog) as Grid)?.Opacity;
                shadowOnBackground = surface.Effect is null && background.Effect is not null;
            };
            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(new Size(10, 10), initialTextSize);
            Assert.Equal(1.04, initialFrame.M11);
            Assert.Equal(1.04, initialFrame.M22);
            Assert.Equal(0d, initialOpacity);
            Assert.True(shadowOnBackground);
            var surface = (Border)dialog.Template.FindName("DialogSurface", dialog);
            var background = (Border)dialog.Template.FindName("DialogBackground", dialog);
            var overlay = (Border)dialog.Template.FindName("DialogOverlay", dialog);
            ScaleTransform scale = Assert.IsType<ScaleTransform>(background.RenderTransform);
            Assert.Same(scale, overlay.RenderTransform);
            Assert.Equal(background.ActualWidth / 2, scale.CenterX);
            Assert.Equal(background.ActualHeight / 2, scale.CenterY);
            Assert.False(surface.RenderTransform.HasAnimatedProperties);
            Motion.SetIsEnabled(window, false);
            await ControlTestWindow.NextFrameAsync();
            Assert.Equal(Matrix.Identity, surface.RenderTransform.Value);
            Assert.Equal(Matrix.Identity, background.RenderTransform.Value);
            Assert.False(background.RenderTransform.HasAnimatedProperties);
            var layer = (Grid)dialog.Template.FindName("DialogFadeLayer", dialog);
            Assert.Equal(1, layer.Opacity);
            Assert.Same(transform, dialog.RenderTransform);
            Motion.SetIsEnabled(window, true);
            await ControlTestWindow.NextFrameAsync();
            Assert.False(layer.HasAnimatedProperties);
            dialog.Hide();
            Assert.Equal(ContentDialogResult.None, await showing);
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task ReopeningFromSiblingRestoration_KeepsSiblingsLockedUntilTheLastClose(
        bool legacy,
        bool switchHost
    ) =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            FrameworkElement host = CreateHost(legacy);
            var trigger = new System.Windows.Controls.Button { Content = "Details" };
            var other = new Border();
            var unavailable = new Border { IsEnabled = false };
            FrameworkElement nextHost = switchHost ? CreateHost(!legacy) : host;
            var panel = new Grid { Children = { trigger, other, unavailable, host } };
            if (switchHost)
            {
                panel.Children.Add(nextHost);
            }

            window.Content = panel;
            var binding = new CommandBinding(ApplicationCommands.Open);
            window.CommandBindings.Add(binding);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(trigger.Focus());
            ContentDialog first = CreateDialog(host);
            ContentDialog next = CreateDialog(nextHost);
            first.CloseButtonText = next.CloseButtonText = "OK";
            Task<ContentDialogResult>? reopened = null;
            trigger.IsEnabledChanged += (_, e) =>
            {
                if ((bool)e.NewValue && reopened is null)
                {
                    reopened = next.ShowAsync(TestContext.Current.CancellationToken);
                }
            };

            Task<ContentDialogResult> shown = first.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(trigger.IsEnabled);
            first.Hide();
            await shown;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.NotNull(reopened);
            Assert.True(next.IsEnabled);
            Assert.True(next.IsKeyboardFocusWithin);
            Assert.False(trigger.IsEnabled);
            Assert.False(other.IsEnabled);
            Assert.Empty(window.CommandBindings);
            next.Hide();
            await reopened;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(trigger.IsEnabled);
            Assert.True(other.IsEnabled);
            Assert.False(unavailable.IsEnabled);
            Assert.Same(binding, Assert.Single(window.CommandBindings.Cast<CommandBinding>()));
            Assert.Same(trigger, Keyboard.FocusedElement);
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task Handoff_EnablesTheNextHostInsideAnInitiallyLockedPanel(bool fromEnable, bool legacy) =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var trigger = new System.Windows.Controls.Button();
            FrameworkElement host = CreateHost(legacy);
            FrameworkElement nextHost = CreateHost(!legacy);
            var extra = new System.Windows.Controls.Button();
            var wrapper = new Grid { Children = { extra, nextHost } };
            window.Content = new Grid { Children = { trigger, wrapper, host } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(trigger.Focus());
            ContentDialog first = CreateDialog(host);
            ContentDialog next = CreateDialog(nextHost);
            first.CloseButtonText = next.CloseButtonText = "OK";
            Task<ContentDialogResult> shown = first.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(wrapper.IsEnabled);

            Task<ContentDialogResult>? reopened = null;
            if (fromEnable)
            {
                trigger.IsEnabledChanged += (_, e) =>
                {
                    if ((bool)e.NewValue && reopened is null)
                    {
                        reopened = next.ShowAsync(TestContext.Current.CancellationToken);
                    }
                };
            }

            first.Hide();
            if (!fromEnable)
            {
                reopened = next.ShowAsync(TestContext.Current.CancellationToken);
            }

            await shown;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.NotNull(reopened);
            Assert.True(next.IsEnabled);
            Assert.True(next.IsKeyboardFocusWithin);
            Assert.False(extra.IsEnabled);
            next.Hide();
            await reopened;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(trigger.IsEnabled);
            Assert.True(wrapper.IsEnabled);
            Assert.True(extra.IsEnabled);
        });

    [Fact]
    public Task ReopeningAfterOriginalTargetUnloads_RestoresTheNewTarget() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var original = new System.Windows.Controls.Button();
            var trigger = new System.Windows.Controls.Button();
            FrameworkElement host = CreateHost(false);
            var panel = new Grid { Children = { original, trigger, host } };
            window.Content = panel;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(original.Focus());

            ContentDialog first = CreateDialog(host);
            ContentDialog next = CreateDialog(host);
            first.CloseButtonText = next.CloseButtonText = "OK";
            Task<ContentDialogResult> shown = first.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            panel.Children.Remove(original);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(original.IsLoaded);

            Task<ContentDialogResult>? reopened = null;
            trigger.IsEnabledChanged += (_, e) =>
            {
                if ((bool)e.NewValue && reopened is null)
                {
                    Assert.True(trigger.Focus());
                    reopened = next.ShowAsync(TestContext.Current.CancellationToken);
                }
            };
            first.Hide();
            await shown;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.NotNull(reopened);
            Assert.True(next.IsKeyboardFocusWithin);
            next.Hide();
            await reopened;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Same(trigger, Keyboard.FocusedElement);
        });

    [Fact]
    public Task Closing_ReevaluatesTheCurrentSiblingBinding() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var source = new Border();
            var sibling = new Border();
            sibling.SetBinding(
                UIElement.IsEnabledProperty,
                new Binding(nameof(source.IsEnabled)) { Source = source }
            );
            var host = new ContentDialogHost { IsDisableSiblingsEnabled = true };
            window.Content = new Grid { Children = { sibling, host } };
            var dialog = new ContentDialog(host);
            Task<ContentDialogResult> shown = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(sibling.IsEnabled);
            source.IsEnabled = false;
            dialog.Hide();
            await shown;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.False(sibling.IsEnabled);
            source.IsEnabled = true;
            Assert.True(sibling.IsEnabled);
        });

    [Fact]
    public Task DialogPeer_ExposesOnlySupportedWindowPatterns() =>
        ControlTestWindow.RunAsync(window =>
        {
            var dialog = new ContentDialog();
            AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(dialog);
            Assert.IsAssignableFrom<IWindowProvider>(peer.GetPattern(PatternInterface.Window));
            Assert.Null(peer.GetPattern(PatternInterface.ScrollItem));
            return Task.CompletedTask;
        });

    private static FrameworkElement CreateHost(bool legacy)
    {
        if (!legacy)
        {
            return new ContentDialogHost { IsDisableSiblingsEnabled = true };
        }

        var presenter = new ContentPresenter();
        ContentDialogHostBehavior.SetIsDisableSiblingsEnabled(presenter, true);
        return presenter;
    }

    private static ContentDialog CreateDialog(FrameworkElement host)
    {
        if (host is ContentDialogHost modern)
        {
            return new ContentDialog(modern);
        }

        // Invoke the public legacy constructor without suppressing deprecation diagnostics.
        return Assert.IsType<ContentDialog>(Activator.CreateInstance(typeof(ContentDialog), host));
    }
}
