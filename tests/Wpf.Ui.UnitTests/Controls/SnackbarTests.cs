// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class SnackbarTests
{
    [Fact]
    public Task Replacement_KeepsTheOutgoingContentUntilTheNextShow() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var service = new SnackbarService();
            service.SetSnackbarPresenter(presenter);
            var icon = new SymbolIcon(SymbolRegular.Info24);
            service.Show("First", "Old", ControlAppearance.Info, icon, Timeout.InfiniteTimeSpan);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Snackbar bar = Assert.IsType<Snackbar>(presenter.Content);
            var titles = new List<object?>();
            bar.Opened += (_, _) => titles.Add(bar.Title);

            service.Show("Second", "Pending", ControlAppearance.Caution, null, TimeSpan.FromSeconds(1));
            service.Show("Third", "Last", ControlAppearance.Success, null, TimeSpan.FromSeconds(9));

            Assert.False(bar.IsShown);
            Assert.Equal("First", bar.Title);
            Assert.Equal("Old", bar.Content);
            Assert.Equal(ControlAppearance.Info, bar.Appearance);
            Assert.Same(icon, bar.Icon);
            Assert.Equal(Timeout.InfiniteTimeSpan, bar.Timeout);

            Assert.True(bar.IsLoaded);
            Assert.True(Motion.GetIsEnabled(bar));
            Motion.SetIsEnabled(window, false);
            Assert.False(Motion.GetIsEnabled(presenter));
            Assert.False(Motion.GetIsEnabled(bar));
            await Dispatcher.Yield(DispatcherPriority.SystemIdle);
            Assert.Same(bar, presenter.Content);
            Assert.Equal(["Third"], titles);
            Assert.True(bar.IsShown);
            Assert.Equal("Last", bar.Content);
            Assert.Equal(ControlAppearance.Success, bar.Appearance);
            Assert.Null(bar.Icon);
            Assert.Equal(TimeSpan.FromSeconds(9), bar.Timeout);
            await presenter.HideCurrent();
        });

    [Fact]
    public Task MotionOff_ShowsAtRestAndPreservesTheQueueAndReadingTime() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var first = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            var second = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            first.Show();
            second.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Grid card = Assert.IsType<Grid>(first.Template.FindName("CardBorderContainer", first));
            Assert.Equal(1, card.Opacity);
            Assert.Equal(0, card.Margin.Bottom);
            Assert.Equal(0, card.RenderTransform.Value.OffsetY);
            Assert.False(card.HasAnimatedProperties);
            Motion.SetIsEnabled(window, true);
            Assert.False(card.HasAnimatedProperties);
            Assert.Same(first, presenter.Content);
            Assert.True(first.IsShown);

            Motion.SetIsEnabled(window, false);
            Task hide = presenter.HideCurrent();
            Assert.True(hide.IsCompletedSuccessfully);
            Assert.Same(second, presenter.Content);
            Assert.True(second.IsShown);
            await presenter.HideCurrent();
            Assert.Null(presenter.Content);
        });

    [Fact]
    public Task Hide_WhenTheFirstFrameIsLate_FinishesTheExitBeforeReplacingTheMessage() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var first = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            var next = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            first.Show();
            next.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Grid card = Assert.IsType<Grid>(first.Template.FindName("CardBorderContainer", first));
            Assert.Equal(1, card.Opacity);
            Motion.SetIsEnabled(window, true);

            Task hide = presenter.HideCurrent();

            // Keep the dispatcher busy past the nominal fade duration, before the first frame.
            Thread.Sleep(120);
            await hide;

            Assert.Equal(0, card.Opacity);
            Assert.Equal(20, card.RenderTransform.Value.OffsetY);
            Assert.Same(next, presenter.Content);
            Motion.SetIsEnabled(window, false);
            await presenter.HideCurrent();
        });

    [Fact]
    public Task Hide_WhenClosedRemovesTheFade_StillAdvancesTheQueue() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var first = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            var next = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            first.Show();
            next.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Grid card = Assert.IsType<Grid>(first.Template.FindName("CardBorderContainer", first));
            first.Closed += (_, _) => card.BeginAnimation(UIElement.OpacityProperty, null);
            Motion.SetIsEnabled(window, true);

            Task hide = presenter.HideCurrent();
            GC.Collect();
            await hide.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.Same(next, presenter.Content);
            Assert.True(next.IsShown);
            Motion.SetIsEnabled(window, false);
            await presenter.HideCurrent();
        });

    [Fact]
    public Task Replacement_DuringExitSurvivesRetemplatingAndAnotherHide() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var first = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            var next = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            var closed = 0;
            first.Closed += (_, _) => closed++;
            first.Show();
            next.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Motion.SetIsEnabled(window, true);

            Task hide = presenter.HideCurrent();
            Task again = presenter.HideCurrent();
            first.Template = new ControlTemplate(typeof(Snackbar));
            first.ApplyTemplate();
            await Task.WhenAll(hide, again);

            Assert.Equal(1, closed);
            Assert.Same(next, presenter.Content);
            Assert.True(next.IsShown);
            Motion.SetIsEnabled(window, false);
            await presenter.HideCurrent();
        });

    [Fact]
    public Task ChangingMotion_DoesNotReplaceBoundTemplateValues() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var bar = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            bar.Show(true);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Grid card = Assert.IsType<Grid>(bar.Template.FindName("CardBorderContainer", bar));
            var transform = new TranslateTransform(0, 4);
            transform.Freeze();
            card.SetBinding(UIElement.RenderTransformProperty, new Binding { Source = transform });
            Motion.SetIsEnabled(window, false);
            Assert.Same(transform, card.RenderTransform);
            Assert.True(BindingOperations.IsDataBound(card, UIElement.RenderTransformProperty));
            await presenter.HideCurrent();
        });

    [Fact]
    public Task DisablingMotionDuringClose_ReleasesContentOnce() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var bar = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            var closed = 0;
            bar.Closed += (_, _) => closed++;
            Task show = presenter.ImmediatelyDisplay(bar);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Task hide = presenter.HideCurrent();
            Assert.False(hide.IsCompleted);
            Assert.True(bar.IsLoaded);
            Assert.True(Motion.GetIsEnabled(bar));
            Motion.SetIsEnabled(window, false);
            Assert.False(Motion.GetIsEnabled(presenter));
            Assert.False(Motion.GetIsEnabled(bar));
            await Dispatcher.Yield(DispatcherPriority.SystemIdle);

            Assert.True(hide.IsCompletedSuccessfully);
            await show;
            Assert.Equal(1, closed);
            Assert.Null(presenter.Content);
        });

    [Theory]
    [InlineData(ControlAppearance.Info, "SnackBarBackground")]
    [InlineData(ControlAppearance.Danger, "InfoBarErrorSeverityBackgroundBrush")]
    [InlineData(ControlAppearance.Caution, "InfoBarWarningSeverityBackgroundBrush")]
    [InlineData(ControlAppearance.Success, "InfoBarSuccessSeverityBackgroundBrush")]
    public Task StatusMessage_UsesThemeTextAndSeverityBrushes(
        ControlAppearance appearance,
        string resource
    ) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var bar = new Snackbar(presenter) { Appearance = appearance, Timeout = Timeout.InfiniteTimeSpan };
            bar.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Same(window.FindResource("SnackBarForeground"), bar.Foreground);
            Assert.Same(bar.Foreground, bar.ContentForeground);
            Assert.Same(window.FindResource(resource), bar.Background);
            Wpf.Ui.Controls.Button close = Assert.IsType<Wpf.Ui.Controls.Button>(
                bar.Template.FindName("CloseButton", bar)
            );
            Assert.Equal(ControlAppearance.Transparent, close.Appearance);
            await presenter.HideCurrent();
        });

    [Fact]
    public Task MotionOff_ReleasesAReplacementStartedFromClosed() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var first = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            var second = new Snackbar(presenter) { Timeout = Timeout.InfiniteTimeSpan };
            first.Closed += (_, _) => second.Show(true);
            first.Show(true);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await presenter.HideCurrent();
            Motion.SetIsEnabled(window, false);
            await Dispatcher.Yield(DispatcherPriority.SystemIdle);

            Assert.Same(second, presenter.Content);
            Assert.True(second.IsShown);
            await presenter.HideCurrent();
        });

    [Fact]
    public Task Service_ShowDuringTitleChangeDoesNotMixTwoRequests() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var service = new SnackbarService();
            service.SetSnackbarPresenter(presenter);
            service.Show("First", "Old", ControlAppearance.Info, null, Timeout.InfiniteTimeSpan);
            Snackbar bar = Assert.IsType<Snackbar>(presenter.Content);
            DependencyPropertyDescriptor title = DependencyPropertyDescriptor.FromProperty(
                Snackbar.TitleProperty,
                typeof(Snackbar)
            );
            void Replace(object? sender, EventArgs e)
            {
                if (bar.Title is "Second")
                {
                    service.Show(
                        "Third",
                        "Current",
                        ControlAppearance.Success,
                        null,
                        Timeout.InfiniteTimeSpan
                    );
                }
            }

            title.AddValueChanged(bar, Replace);
            try
            {
                service.Show("Second", "Stale", ControlAppearance.Danger, null, TimeSpan.FromSeconds(2));
                Assert.Equal("Third", bar.Title);
                Assert.Equal("Current", bar.Content);
                Assert.Equal(ControlAppearance.Success, bar.Appearance);
                Assert.Equal(Timeout.InfiniteTimeSpan, bar.Timeout);
            }
            finally
            {
                title.RemoveValueChanged(bar, Replace);
                await presenter.HideCurrent();
            }
        });

    [Fact]
    public Task Service_PassesPopulatedMessagesToAnOverriddenPresenter() =>
        ControlTestWindow.RunAsync(window =>
        {
            var presenter = new RecordingPresenter();
            window.Content = presenter;
            var service = new SnackbarService();
            service.SetSnackbarPresenter(presenter);
            var icon = new SymbolIcon(SymbolRegular.Info24);
            service.Show("First", "Old", ControlAppearance.Info, null, TimeSpan.Zero);
            service.Show("Second", "New", ControlAppearance.Caution, icon, TimeSpan.FromSeconds(7));

            Assert.Equal(["First", "Second"], presenter.Titles);
            Snackbar last = Assert.IsType<Snackbar>(presenter.Last);
            Assert.Equal("New", last.Content);
            Assert.Equal(ControlAppearance.Caution, last.Appearance);
            Assert.Same(icon, last.Icon);
            Assert.Equal(TimeSpan.FromSeconds(7), last.Timeout);
            return Task.CompletedTask;
        });

    private sealed class RecordingPresenter : SnackbarPresenter
    {
        public List<object?> Titles { get; } = [];

        public Snackbar? Last { get; private set; }

        public override Task ImmediatelyDisplay(Snackbar snackbar)
        {
            Titles.Add(snackbar.Title);
            Last = snackbar;
            return Task.CompletedTask;
        }
    }
}
