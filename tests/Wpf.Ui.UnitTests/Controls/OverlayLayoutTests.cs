// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using UiButton = Wpf.Ui.Controls.Button;

namespace Wpf.Ui.UnitTests.Controls;

public class OverlayLayoutTests
{
    [Theory]
    [InlineData(false, true, "SecondaryButton")]
    [InlineData(true, false, "CloseButton")]
    public Task SecondaryDefault_OnlyFallsBackToCloseWhenSecondaryIsUnavailable(
        bool primary,
        bool secondary,
        string expected
    ) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            window.Height = 360;
            var dialog = new ContentDialog
            {
                PrimaryButtonText = "Apply",
                SecondaryButtonText = "Details",
                IsPrimaryButtonEnabled = primary,
                IsSecondaryButtonEnabled = secondary,
                DefaultButton = ContentDialogButton.Secondary,
            };
            window.Content = dialog;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            IEnumerable<UiButton> buttons = new[]
            {
                "PrimaryButton",
                "SecondaryButton",
                "CloseButton",
            }.Select(name => (UiButton)dialog.Template.FindName(name, dialog));
            UiButton target = Assert.Single(buttons, b => b.IsVisible && b.IsEnabled && b.IsDefault);
            Assert.Equal(expected, target.Name);
        });

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, "")]
    [InlineData(true, null)]
    [InlineData(true, "")]
    public Task EmptySlots_LeaveNoGapUnlessATemplateSuppliesContent(bool snackbar, string? empty) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            window.Height = 400;
            ContentControl overlay = snackbar
                ? new Snackbar(new SnackbarPresenter()) { IsShown = true }
                : new ContentDialog { IsFooterVisible = false };
            DependencyProperty titleProperty = snackbar
                ? Snackbar.TitleProperty
                : ContentDialog.TitleProperty;
            DependencyProperty templateProperty = snackbar
                ? Snackbar.TitleTemplateProperty
                : ContentDialog.TitleTemplateProperty;
            overlay.SetValue(titleProperty, empty);
            overlay.Content = "Body";
            window.Content = overlay;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var title = (ContentPresenter)overlay.Template.FindName("TitleContentPresenter", overlay);
            var body = (ContentPresenter)overlay.Template.FindName("BodyContentPresenter", overlay);
            string surfaceName = snackbar ? "CardBorder" : "DialogSurface";
            var surface = (Border)overlay.Template.FindName(surfaceName, overlay);
            Assert.Equal(Visibility.Collapsed, title.Visibility);
            Assert.True(body.ActualHeight > 0);
            double bodyTop = Bounds(body, surface).Top;

            overlay.SetValue(titleProperty, "Title");
            overlay.Content = empty;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(Visibility.Collapsed, body.Visibility);
            Assert.True(title.ActualHeight > 0);
            Assert.Equal(0, title.Margin.Bottom);
            Assert.InRange(Bounds(title, surface).Top - bodyTop, -1, 1);

            var visual = new FrameworkElementFactory(typeof(Border));
            visual.SetValue(FrameworkElement.HeightProperty, 28d);
            var template = new DataTemplate { VisualTree = visual };
            overlay.SetValue(templateProperty, template);
            overlay.SetValue(titleProperty, empty);
            overlay.ContentTemplate = template;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.InRange(title.ActualHeight, 27, 29);
            Assert.InRange(body.ActualHeight, 27, 29);
            double gap = Bounds(body, surface).Top - Bounds(title, surface).Bottom;
            Assert.InRange(gap, snackbar ? 3 : 11, snackbar ? 5 : 13);
        });

    [Fact]
    public Task EmptyString_StillDisplaysLiteralTextFromTheFormat() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            var snackbar = new Snackbar(new SnackbarPresenter()) { IsShown = true };
            var dialog = new ContentDialog { IsFooterVisible = false };
            foreach (ContentControl overlay in new ContentControl[] { snackbar, dialog })
            {
                overlay.ContentStringFormat = "Result {0}";
                overlay.Content = string.Empty;
                window.Content = overlay;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

                var body = (ContentPresenter)overlay.Template.FindName("BodyContentPresenter", overlay);
                Assert.True(body.IsVisible);
                System.Windows.Controls.TextBlock label = Assert.IsType<System.Windows.Controls.TextBlock>(
                    VisualTreeHelper.GetChild(body, 0)
                );
                Assert.Equal("Result ", label.Text);
            }
        });

    [Fact]
    public Task Dialog_AlignsWideContentWithActionsAndHonorsCustomPadding() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            window.Width = 1024;
            window.Height = 540;
            var host = new ContentDialogHost();
            window.Content = host;
            var dialog = new ContentDialog(host)
            {
                DialogMaxWidth = 840,
                Title = "Confirm",
                Content = new Border { Width = 720, Height = 64 },
                SecondaryButtonText = "Details",
            };
            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var surface = (Border)dialog.Template.FindName("DialogSurface", dialog);
            var title = (ContentPresenter)dialog.Template.FindName("TitleContentPresenter", dialog);
            var body = (ContentPresenter)dialog.Template.FindName("BodyContentPresenter", dialog);
            var secondary = (UiButton)dialog.Template.FindName("SecondaryButton", dialog);
            var close = (UiButton)dialog.Template.FindName("CloseButton", dialog);
            Assert.InRange(body.ActualWidth, 719, 721);
            Assert.InRange(Bounds(title, surface).Top, 24, 26);
            Assert.InRange(Bounds(body, surface).Top - Bounds(title, surface).Bottom, 11, 13);
            Assert.InRange(Bounds(body, surface).Left - Bounds(secondary, surface).Left, -1, 1);
            Assert.InRange(Bounds(close, surface).Left - Bounds(secondary, surface).Right, 7, 9);
            Assert.InRange(Bounds(close, surface).Right - Bounds(body, surface).Right, -1, 1);

            dialog.Padding = new Thickness(16, 12, 20, 8);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.InRange(Bounds(title, surface).Top, 12, 14);
            Assert.InRange(Bounds(body, surface).Left, 16, 18);
            Assert.InRange(Bounds(secondary, surface).Left, 16, 18);
            Assert.InRange(surface.ActualWidth - Bounds(close, surface).Right, 20, 22);
            dialog.Hide();
            Assert.Equal(ContentDialogResult.None, await showing);
        });

    [Fact]
    public Task TallButtons_LeaveRoomToReadTheDialogAndReachEveryAction() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            window.Width = 650;
            window.Height = 520;
            var host = new ContentDialogHost();
            window.Content = host;
            var dialog = new ContentDialog(host)
            {
                DialogMaxWidth = 240,
                DialogMaxHeight = 200,
                Title = "Confirm",
                Content = new string('W', 120),
                PrimaryButtonText = new string('W', 36),
                SecondaryButtonText = "Edit",
                CloseButtonText = "No",
            };
            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var body = (ScrollViewer)dialog.Template.FindName("PART_ContentScroll", dialog);
            Assert.True(body.ViewportHeight >= 48, $"Body viewport: {body.ViewportHeight}");
            var actions = (ScrollViewer)dialog.Template.FindName("PART_CommandScroll", dialog);
            Assert.True(actions.ScrollableHeight > 0 && actions.IsTabStop);
            Assert.Equal(0, actions.ScrollableWidth);
            var close = (UiButton)dialog.Template.FindName("CloseButton", dialog);
            var secondary = (UiButton)dialog.Template.FindName("SecondaryButton", dialog);
            var primary = (UiButton)dialog.Template.FindName("PrimaryButton", dialog);
            Assert.True(primary.IsDefault && close.IsCancel);
            foreach (UiButton button in new[] { primary, secondary, close })
            {
                button.BringIntoView();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Rect visible = Rect.Intersect(Bounds(button, dialog), Bounds(actions, dialog));
                Assert.True(visible.Height >= 24 && visible.Width >= 24);
            }

            body.ScrollToBottom();
            actions.ScrollToBottom();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(body.VerticalOffset > 0 && actions.VerticalOffset > 0);
            Assert.True(Bounds(body, dialog).Bottom <= Bounds(actions, dialog).Top + 1);

            dialog.DialogMaxWidth = 540;
            dialog.DialogMaxHeight = 400;
            dialog.PrimaryButtonText = "Save";
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0, actions.ScrollableHeight);
            Assert.False(actions.IsTabStop);
            dialog.TemplateButtonCommand.Execute(close.CommandParameter);
            Assert.Equal(ContentDialogResult.None, await showing);
        });

    [Fact]
    public Task Dialog_WrapsLongStringsAndScrollsTheTitleWithoutMovingActions() =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            window.Width = 420;
            window.Height = 360;
            var host = new ContentDialogHost();
            window.Content = host;
            var dialog = new ContentDialog(host)
            {
                Title = new string('W', 72),
                Content = new string('W', 128),
                PrimaryButtonText = "_Restart the application",
                CloseButtonText = "Cancel",
            };
            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var viewer = (ScrollViewer)dialog.Template.FindName("PART_ContentScroll", dialog);
            var title = (ContentPresenter)dialog.Template.FindName("TitleContentPresenter", dialog);
            var body = (ContentPresenter)dialog.Template.FindName("BodyContentPresenter", dialog);
            var primary = (UiButton)dialog.Template.FindName("PrimaryButton", dialog);
            var close = (UiButton)dialog.Template.FindName("CloseButton", dialog);
            Assert.True(title.ActualHeight > 40 && body.ActualHeight > 40);
            Assert.True(viewer.IsTabStop && viewer.ScrollableHeight > 0);
            Assert.Equal(0, viewer.ScrollableWidth);
            Assert.True(primary.ActualHeight > close.ActualHeight);
            Assert.True(primary.IsDefault && close.IsCancel);
            Rect initial = Bounds(close, dialog);
            double titleTop = Bounds(title, dialog).Top;

            viewer.ScrollToBottom();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.True(Bounds(title, dialog).Top < titleTop);
            Assert.Equal(initial, Bounds(close, dialog));
            Assert.True(Bounds(viewer, dialog).Bottom <= initial.Top);
            Assert.Same(dialog.TemplateButtonCommand, close.Command);
            dialog.TemplateButtonCommand.Execute(close.CommandParameter);
            Assert.Equal(ContentDialogResult.None, await showing);
        });

    [Theory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public Task Snackbar_ReservesAnAccessibleDismissTargetBesideWrappedText(FlowDirection direction) =>
        ControlTestWindow.RunAsync(async window =>
        {
            Motion.SetIsEnabled(window, false);
            window.Width = 340;
            window.Height = 480;
            var presenter = new SnackbarPresenter();
            window.Content = presenter;
            var bar = new Snackbar(presenter)
            {
                FlowDirection = direction,
                Title = "Result",
                Content = new string('W', 56),
                Icon = new SymbolIcon(SymbolRegular.Info24),
                Timeout = Timeout.InfiniteTimeSpan,
            };
            bar.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var card = (Border)bar.Template.FindName("CardBorder", bar);
            var title = (ContentPresenter)bar.Template.FindName("TitleContentPresenter", bar);
            var body = (ContentPresenter)bar.Template.FindName("BodyContentPresenter", bar);
            var close = (UiButton)bar.Template.FindName("CloseButton", bar);
            Assert.Equal(new Thickness(16, 0, 0, 0), card.Padding);
            Assert.True(body.ActualHeight > title.ActualHeight);
            Assert.InRange(Bounds(body, card).Top - Bounds(title, card).Bottom, 3, 5);
            Assert.True(close.Focusable && close.IsTabStop);
            Assert.True(close.ActualWidth >= 37 && close.ActualHeight >= 37);
            Assert.Equal(ApplicationCommands.Close.Text, AutomationProperties.GetName(close));
            Assert.Equal(ApplicationCommands.Close.Text, Assert.IsType<string>(close.ToolTip));
            Assert.True(
                direction == FlowDirection.LeftToRight
                    ? Bounds(body, window).Right < Bounds(close, window).Left
                    : Bounds(body, window).Left > Bounds(close, window).Right
            );

            double width = body.ActualWidth;
            bar.IsCloseButtonEnabled = false;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(close.IsVisible);
            Assert.InRange(body.ActualWidth - width, 47, 49);

            bar.Padding = new Thickness(12);
            bar.IsCloseButtonEnabled = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(bar.Padding, card.Padding);
            Assert.True(close.IsVisible);
            Assert.Same(bar.TemplateButtonCommand, close.Command);
            bar.TemplateButtonCommand.Execute(close.CommandParameter);
            Assert.False(bar.IsShown);
            Assert.Null(presenter.Content);
        });

    private static Rect Bounds(FrameworkElement element, FrameworkElement ancestor) =>
        element.TransformToAncestor(ancestor).TransformBounds(new Rect(element.RenderSize));
}
