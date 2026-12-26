// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Reflection;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using Button = System.Windows.Controls.Button;

namespace Wpf.Ui.UnitTests.Controls;

public class ContentDialogFocusTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task ClosingDialog_RestoresReenabledCommand(bool legacy, bool disableSiblings) =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var session = new Session(window, legacy, disableSiblings);
            bool unlockedBeforeEnable = false;
            session.Dialog.Closed += (_, _) =>
                window.Dispatcher.InvokeAsync(
                    () =>
                    {
                        unlockedBeforeEnable =
                            window.InputBindings.Count == 1 && window.CommandBindings.Count == 1;
                        session.Command.Enable();
                    },
                    DispatcherPriority.Background
                );

            await session.OpenAsync();
            session.Dialog.Hide();
            await session.CheckReleasedAsync();

            Assert.True(unlockedBeforeEnable);
            Assert.True(session.Button.IsEnabled);
            Assert.Same(session.Button, Keyboard.FocusedElement);
        });

    [Fact]
    public Task DisabledButton_DoesNotRetainFocusRequestAfterIdle() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var session = new Session(window, false, true);
            await session.OpenAsync();
            session.Dialog.Hide();
            await session.CheckReleasedAsync();
            Assert.False(session.Button.IsEnabled);
            session.Command.Enable();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.NotSame(session.Button, Keyboard.FocusedElement);
        });

    [Fact]
    public Task ClosingDialog_RespectsNewKeyboardFocus() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var session = new Session(window, false, false);
            await session.OpenAsync();
            bool choseSearch = false;
            session.Dialog.Closed += (_, _) =>
            {
                session.Command.Enable();
                _ = window.Dispatcher.InvokeAsync(
                    () => choseSearch = session.Search.Focus(),
                    DispatcherPriority.Loaded
                );
            };
            session.Dialog.Hide();
            await session.CheckReleasedAsync();
            Assert.True(choseSearch);
            Assert.Same(session.Search, Keyboard.FocusedElement);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ClosingDialog_DoesNotFocusARecycledButton(bool changeParameter) =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var session = new Session(window, false, false);
            await session.OpenAsync();
            if (changeParameter)
            {
                session.Button.CommandParameter = new object();
            }
            else
            {
                session.Button.DataContext = new object();
            }

            session.Command.Enable();
            session.Dialog.Hide();
            await session.CheckReleasedAsync();
            Assert.NotSame(session.Button, Keyboard.FocusedElement);
        });

    [Fact]
    public Task ClosingDialog_DoesNotScrollBackToAnOffscreenButton() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var button = new Button { Content = "Details", Height = 40 };
            var viewer = new System.Windows.Controls.ScrollViewer
            {
                Content = new StackPanel { Children = { button, new Border { Height = 400 } } },
            };
            var host = new ContentDialogHost();
            window.Content = new Grid { Children = { viewer, host } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(button.Focus());
            Assert.Same(button, Keyboard.FocusedElement);
            var dialog = new ContentDialog(host) { CloseButtonText = "OK" };
            Task<ContentDialogResult> shown = dialog.ShowAsync();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(dialog.IsKeyboardFocusWithin);
            viewer.ScrollToBottom();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            double offset = viewer.VerticalOffset;
            Assert.True(button.IsVisible && offset > button.ActualHeight);

            dialog.Hide();
            await shown;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.NotSame(button, Keyboard.FocusedElement);
            Assert.Equal(offset, viewer.VerticalOffset);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Tab_ReachesScrollableContentOnlyWhileItOverflows(bool horizontal) =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            window.Width = 640;
            window.Height = 480;
            Motion.SetIsEnabled(window, false);
            var host = new ContentDialogHost();
            window.Content = host;
            var content = new Border { Width = 24, Height = 24 };
            var dialog = new ContentDialog(host) { Content = content, CloseButtonText = "Close" };
            if (horizontal)
            {
                ScrollViewer.SetHorizontalScrollBarVisibility(dialog, ScrollBarVisibility.Auto);
            }

            Task<ContentDialogResult> showing = dialog.ShowAsync(TestContext.Current.CancellationToken);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var viewer = (ScrollViewer)dialog.Template.FindName("PART_ContentScroll", dialog);
            var close = (Button)dialog.Template.FindName("CloseButton", dialog);
            Assert.False(viewer.IsTabStop);
            Assert.Same(close, Keyboard.FocusedElement);

            DependencyProperty dimension = horizontal
                ? FrameworkElement.WidthProperty
                : FrameworkElement.HeightProperty;
            content.SetValue(dimension, 1200d);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True((horizontal ? viewer.ScrollableWidth : viewer.ScrollableHeight) > 0);
            Assert.True(close.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
            Assert.Same(viewer, Keyboard.FocusedElement);
            viewer.RaiseEvent(
                new KeyEventArgs(
                    Keyboard.PrimaryDevice,
                    PresentationSource.FromVisual(viewer),
                    Environment.TickCount,
                    horizontal ? Key.End : Key.PageDown
                )
                {
                    RoutedEvent = Keyboard.KeyDownEvent,
                }
            );
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True((horizontal ? viewer.HorizontalOffset : viewer.VerticalOffset) > 0);

            content.SetValue(dimension, 24d);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(viewer.IsTabStop);
            Assert.True(viewer.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
            Assert.Same(close, Keyboard.FocusedElement);
            dialog.Hide();
            Assert.Equal(ContentDialogResult.None, await showing);
        });

    [Fact]
    public Task ReopeningAfterAwaitAtInputPriority_KeepsFocusAndBindingsUntilLastClose() =>
        ControlTestWindow.RunWithFocusAsync(async window =>
        {
            var button = new Button { Content = "Details" };
            var host = new ContentDialogHost { IsDisableSiblingsEnabled = true };
            window.Content = new Grid { Children = { button, host } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(button.Focus());
            Assert.Same(button, Keyboard.FocusedElement);
            var first = new ContentDialog(host) { CloseButtonText = "OK" };
            var second = new ContentDialog(host) { CloseButtonText = "OK" };
            var binding = new CommandBinding(ApplicationCommands.Open);
            window.CommandBindings.Add(binding);
            int releases = 0;
            button.IsEnabledChanged += (_, e) => releases += (bool)e.NewValue ? 1 : 0;

            async Task ShowBothAsync()
            {
                await first.ShowAsync();
                await second.ShowAsync();
            }

            Task both = window.Dispatcher.InvokeAsync(ShowBothAsync, DispatcherPriority.Input).Task.Unwrap();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(first.IsKeyboardFocusWithin);
            first.Hide();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(second.IsKeyboardFocusWithin);
            Assert.Empty(window.CommandBindings);
            Assert.Equal(0, releases);
            second.Hide();
            await both;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(1, releases);
            Assert.Same(binding, Assert.Single(window.CommandBindings.Cast<CommandBinding>()));
            Assert.Same(button, Keyboard.FocusedElement);
        });

    private sealed class Session
    {
        private readonly Window _window;
        private readonly bool _disableSiblings;
        private readonly KeyBinding _key = new(ApplicationCommands.Open, Key.O, ModifierKeys.Control);
        private readonly CommandBinding _binding = new(ApplicationCommands.Open);
        private readonly StackPanel _panel = new();

        public Button Button { get; } = new() { Content = "Details", DataContext = new object() };

        public System.Windows.Controls.TextBox Search { get; } = new();

        public ContentDialog Dialog { get; } = new() { CloseButtonText = "OK" };

        public DialogCommand Command { get; }

        public Session(Window window, bool legacy, bool disableSiblings)
        {
            _disableSiblings = disableSiblings;
            _window = window;
            var service = new ContentDialogService();
            FrameworkElement host;
            if (legacy)
            {
                var presenter = new ContentPresenter();
                ContentDialogHostBehavior.SetIsDisableSiblingsEnabled(presenter, disableSiblings);
                MethodInfo? setHost = typeof(ContentDialogService).GetMethod(
                    "SetDialogHost",
                    [typeof(ContentPresenter)]
                );
                Assert.NotNull(setHost);
                setHost.Invoke(service, [presenter]);
                host = presenter;
            }
            else
            {
                var modern = new ContentDialogHost { IsDisableSiblingsEnabled = disableSiblings };
                service.SetDialogHost(modern);
                host = modern;
            }

            Command = new DialogCommand(() => service.ShowAsync(Dialog, CancellationToken.None));
            Button.CommandParameter = Button.DataContext;
            Button.Command = Command;
            _panel.Children.Add(Button);
            _panel.Children.Add(Search);
            window.Content = new Grid { Children = { _panel, host } };
            window.InputBindings.Add(_key);
            window.CommandBindings.Add(_binding);
        }

        public async Task OpenAsync()
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(_window.IsActive);
            Assert.True(Button.Focus());
            Assert.Same(Button, Keyboard.FocusedElement);

            await Dispatcher.Yield(DispatcherPriority.Input);
            var source = PresentationSource.FromVisual(Button);
            var enter = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Enter)
            {
                RoutedEvent = Keyboard.KeyDownEvent,
            };
            Button.RaiseEvent(enter);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.True(enter.Handled);
            Assert.True(Dialog.IsKeyboardFocusWithin);
            Assert.False(Button.IsEnabled);
            Assert.Equal(!_disableSiblings, _panel.IsEnabled);
            Assert.Empty(_window.InputBindings);
            Assert.Empty(_window.CommandBindings);
        }

        public async Task CheckReleasedAsync()
        {
            Assert.Equal(ContentDialogResult.None, await Command.Showing);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(_window.IsActive);
            Assert.True(_panel.IsEnabled);
            Assert.Same(_key, Assert.Single(_window.InputBindings.Cast<InputBinding>()));
            Assert.Same(_binding, Assert.Single(_window.CommandBindings.Cast<CommandBinding>()));
        }
    }

    private sealed class DialogCommand(Func<Task<ContentDialogResult>> show) : ICommand
    {
        private bool _enabled = true;

        public event EventHandler? CanExecuteChanged;

        public Task<ContentDialogResult> Showing { get; private set; } =
            Task.FromResult(ContentDialogResult.None);

        public bool CanExecute(object? parameter) => _enabled;

        public void Execute(object? parameter)
        {
            Showing = show();
            _enabled = false;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Enable()
        {
            _enabled = true;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
