// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

#pragma warning disable IDE0008 // Use explicit type instead of 'var'

/// <summary>
/// Controller that manages the runtime behavior of a single <see cref="ContentDialogHost"/> instance.
/// It handles storing/restoring focus, blocking/unblocking window input, disabling/restoring sibling UI elements,
/// and temporarily removing window-level input and command bindings while a dialog is active.
/// </summary>
/// <remarks>
/// This type is internal and intended to be used from the UI thread only. Members are not thread-safe and
/// callers should invoke its methods on the host Dispatcher.
/// </remarks>
internal sealed class ContentDialogHostController
{
    // During a host swap, WPF can attach the successor before Unloaded reaches its predecessor.
    private static readonly DependencyProperty ActiveControllerProperty = DependencyProperty.RegisterAttached(
        "ActiveController",
        typeof(ContentDialogHostController),
        typeof(ContentDialogHostController)
    );

    private readonly FrameworkElement _host;
    private readonly HashSet<DependencyObject> _disabledElements = [];
    private readonly Dictionary<InputBinding, InputBindingCommandState> _inputBindingCommandStates = [];

    private List<InputBinding>? _hostInputBindings;
    private List<CommandBinding>? _hostCommandBindings;

    private Window? _window;
    private DispatcherOperation? _pendingRestore;
    private bool _siblingsIsDisabled;

    private FocusTarget? _focusTarget;
    private DispatcherOperation? _pendingFocus;

    // ReSharper disable once ReplaceWithFieldKeyword
    // Backing field for IsDisableSiblingsEnabled property.
    private bool _isDisableSiblingsEnabled;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentDialogHostController"/> class for the specified host element.
    /// </summary>
    /// <param name="host">The dependency object that acts as the dialog host (typically a <see cref="ContentDialogHost"/>).</param>
    public ContentDialogHostController(FrameworkElement host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>
    /// Gets or sets a value indicating whether sibling elements of the dialog host should be disabled
    /// while the dialog is displayed.
    /// </summary>
    public bool IsDisableSiblingsEnabled
    {
        get => _isDisableSiblingsEnabled;
        set
        {
            if (_isDisableSiblingsEnabled == value)
            {
                return;
            }

            _isDisableSiblingsEnabled = value;

            if (_window is null)
            {
                return;
            }

            if (_isDisableSiblingsEnabled && !_siblingsIsDisabled)
            {
                DisableHostSiblings();
            }
            else if (!_isDisableSiblingsEnabled && _siblingsIsDisabled)
            {
                RestoreDialogHostSiblings();
            }
        }
    }

    public void OnContentChanged(object? oldContent, object? newContent)
    {
        // Unloaded is not raised for a dialog displaced before its first layout.
        if (oldContent is ContentDialog previous && !ReferenceEquals(oldContent, newContent))
        {
            previous.DismissFromHost(_host);
        }

        if (oldContent is null && newContent is not null)
        {
            _host.Loaded += OnHostLoaded;
            _host.Unloaded += OnHostUnloaded;
            _ = _pendingRestore?.Abort();
            _pendingRestore = null;
            AttachWindow();
        }
        else if (oldContent is not null && newContent is null)
        {
            _host.Loaded -= OnHostLoaded;
            _host.Unloaded -= OnHostUnloaded;

            // A caller awaiting ShowAsync at Input priority can open a second dialog.
            // Its continuation is posted after Content is cleared, so let it run before unlocking.
            if (_window is not null)
            {
                _pendingRestore = _host.Dispatcher.BeginInvoke(
                    DispatcherPriority.Background,
                    new Action(RestoreWindow)
                );
            }
        }
    }

    private void OnHostLoaded(object sender, RoutedEventArgs e) => AttachWindow();

    private void OnHostUnloaded(object sender, RoutedEventArgs e) => DetachWindow();

    private void AttachWindow()
    {
        var window = Window.GetWindow(_host);
        if (ReferenceEquals(_window, window))
        {
            return;
        }

        DetachWindow();
        if (window is null)
        {
            return;
        }

        if (window.GetValue(ActiveControllerProperty) is ContentDialogHostController previous)
        {
            TrackFocus(previous._focusTarget);
            if (IsDisableSiblingsEnabled)
            {
                // Carry the disabled siblings through the handoff without briefly enabling them.
                _disabledElements.UnionWith(previous._disabledElements);
                previous._disabledElements.Clear();
            }

            previous.DetachWindow();
        }
        else if (
            window.IsActive
            && Keyboard.FocusedElement is DependencyObject target
            && Window.GetWindow(target) == window
        )
        {
            TrackFocus(new FocusTarget(window, Keyboard.FocusedElement));
        }

        _window = window;
        window.SetValue(ActiveControllerProperty, this);
        window.Closed += OnWindowClosed;
        BlockHostWindowInput(window);
        if (IsDisableSiblingsEnabled)
        {
            DisableHostSiblings();
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (_host.GetValue(ContentPresenter.ContentProperty) is ContentDialog dialog)
        {
            dialog.DismissFromHost(_host);
        }

        DetachWindow();
    }

    private void DetachWindow()
    {
        ClearFocusTarget();
        ReleaseWindowInput();
    }

    private void ReleaseWindowInput()
    {
        if (_window is not { } window)
        {
            return;
        }

        _ = _pendingRestore?.Abort();
        _pendingRestore = null;
        _window = null;
        window.Closed -= OnWindowClosed;
        window.ClearValue(ActiveControllerProperty);
        UnblockHostWindowInput(window);
        if (_siblingsIsDisabled)
        {
            RestoreDialogHostSiblings();
        }
    }

    private void RestoreWindow()
    {
        _pendingRestore = null;
        var target = _focusTarget;
        ReleaseWindowInput();

        // Restoring a sibling's IsEnabled can itself open a new dialog.
        if (target is not null && ReferenceEquals(target, _focusTarget))
        {
            RestoreFocus();
        }
    }

    private void TrackFocus(FocusTarget? target)
    {
        _focusTarget = target;
        if (target is null)
        {
            return;
        }

        target.Owner.Deactivated += OnFocusTargetInvalidated;
        _host.Unloaded += OnFocusTargetInvalidated;
        if (target.Element is FrameworkElement element)
        {
            element.Unloaded += OnFocusTargetInvalidated;
        }
    }

    private void OnFocusTargetInvalidated(object? sender, EventArgs e) => ClearFocusTarget();

    private void ClearFocusTarget()
    {
        _ = _pendingFocus?.Abort();
        _pendingFocus = null;
        if (_focusTarget is not { } target)
        {
            return;
        }

        _focusTarget = null;
        target.Owner.Deactivated -= OnFocusTargetInvalidated;
        _host.Unloaded -= OnFocusTargetInvalidated;
        if (target.Element is FrameworkElement element)
        {
            element.Unloaded -= OnFocusTargetInvalidated;
        }
    }

    private void RestoreFocus()
    {
        var target = _focusTarget;
        if (
            target is null
            || !target.Owner.IsActive
            || target.Owner.GetValue(ActiveControllerProperty) is not null
            || Window.GetWindow(_host) != target.Owner
            || !target.IsCurrent()
            || (
                Keyboard.FocusedElement is { } focused
                && focused != target.Owner
                && !_host.IsKeyboardFocusWithin
            )
        )
        {
            ClearFocusTarget();
            return;
        }

        // An async command may still be updating CanExecute. Give queued work one turn,
        // with the window already unlocked. Never wait for an unrelated future enable.
        if (!target.Element.IsEnabled && _pendingFocus is null)
        {
            _pendingFocus = _host.Dispatcher.InvokeAsync(RestoreFocus, DispatcherPriority.ContextIdle);
            return;
        }

        ClearFocusTarget();
        if (target.Element.IsEnabled)
        {
            _ = target.Element.Focus();
        }
    }

    private void DisableHostSiblings()
    {
        var parent = GetParent(_host);
        if (parent == null)
        {
            return;
        }

        switch (parent)
        {
            case Panel panel:
            {
                foreach (var child in panel.Children.OfType<UIElement>())
                {
                    DisableNonHostElement(child);
                }

                break;
            }

            case ContentControl contentControl:
            {
                if (contentControl.Content is DependencyObject content)
                {
                    DisableNonHostElement(content);
                }

                break;
            }

            case Decorator decorator:
            {
                if (decorator.Child is DependencyObject child)
                {
                    DisableNonHostElement(child);
                }

                break;
            }

            case ItemsControl itemsControl:
            {
                foreach (var item in itemsControl.Items)
                {
                    var container = itemsControl.ItemContainerGenerator.ContainerFromItem(item);
                    if (container != null)
                    {
                        DisableNonHostElement(container);
                    }
                }

                break;
            }

            case Visual
            or Visual3D:
            {
                var count = VisualTreeHelper.GetChildrenCount(parent);
                for (var i = 0; i < count; i++)
                {
                    var child = VisualTreeHelper.GetChild(parent, i);
                    DisableNonHostElement(child);
                }

                break;
            }

            default:
            {
                foreach (var obj in LogicalTreeHelper.GetChildren(parent).OfType<object>())
                {
                    if (obj is DependencyObject d)
                    {
                        DisableNonHostElement(d);
                    }
                }

                break;
            }
        }

        _siblingsIsDisabled = true;
    }

    private void RestoreDialogHostSiblings()
    {
        foreach (var obj in _disabledElements)
        {
            switch (obj)
            {
                case UIElement ui:
                    ui.SetCurrentValue(UIElement.IsEnabledProperty, true);
                    break;

                case FrameworkContentElement fce:
                    fce.SetCurrentValue(ContentElement.IsEnabledProperty, true);
                    break;
            }
        }

        _disabledElements.Clear();
        _siblingsIsDisabled = false;
    }

    private void DisableNonHostElement(DependencyObject? d)
    {
        if (d == null)
        {
            return;
        }

        if (IsPartOfHost(d) || ReferenceEquals(d, _host))
        {
            return;
        }

        var dp = d;
        DependencyObject? cc = null;

        // Special handling for the TitleBar
        if (d is TitleBar titleBar)
        {
            dp = titleBar.TrailingContent as DependencyObject;
            cc = titleBar.CenterContent as DependencyObject;
        }

        try
        {
            switch (dp)
            {
                case UIElement { IsEnabled: true } ui:
                    _disabledElements.Add(dp);
                    ui.SetCurrentValue(UIElement.IsEnabledProperty, false);
                    break;

                case FrameworkContentElement { IsEnabled: true } fce:
                    _disabledElements.Add(dp);
                    fce.SetCurrentValue(ContentElement.IsEnabledProperty, false);
                    break;
            }

            // for TitleBar new CenterContent
            switch (cc)
            {
                case UIElement { IsEnabled: true } ccui:
                    _disabledElements.Add(cc);
                    ccui.SetCurrentValue(UIElement.IsEnabledProperty, false);
                    break;

                case FrameworkContentElement { IsEnabled: true } ccfce:
                    _disabledElements.Add(cc);
                    ccfce.SetCurrentValue(ContentElement.IsEnabledProperty, false);
                    break;
            }
        }
        catch
        {
            // Ignore single element disable failure.
        }
    }

    private void BlockHostWindowInput(Window window)
    {
        AccessKeyManager.AddAccessKeyPressedHandler(window, HostAccessKeySuppressHandler);
        CommandManager.AddPreviewExecutedHandler(window, PreviewExecutedSuppressHandler);
        CommandManager.AddPreviewCanExecuteHandler(window, PreviewCanExecuteSuppressHandler);

        if (window.InputBindings.Count > 0 && _hostInputBindings == null)
        {
            _hostInputBindings = [.. window.InputBindings.Cast<InputBinding>()];
            _inputBindingCommandStates.Clear();

            foreach (var inputBinding in _hostInputBindings)
            {
                var commandBinding = BindingOperations.GetBindingBase(
                    inputBinding,
                    InputBinding.CommandProperty
                );
                var commandValue = commandBinding == null ? inputBinding.Command : null;

                if (commandBinding != null)
                {
                    BindingOperations.ClearBinding(inputBinding, InputBinding.CommandProperty);
                }

                _inputBindingCommandStates[inputBinding] = new InputBindingCommandState(
                    commandBinding,
                    commandValue
                );
            }

            window.InputBindings.Clear();
        }

        if (window.CommandBindings.Count > 0 && _hostCommandBindings == null)
        {
            _hostCommandBindings = [.. window.CommandBindings.Cast<CommandBinding>()];
            window.CommandBindings.Clear();
        }
    }

    private void UnblockHostWindowInput(Window window)
    {
        AccessKeyManager.RemoveAccessKeyPressedHandler(window, HostAccessKeySuppressHandler);
        CommandManager.RemovePreviewExecutedHandler(window, PreviewExecutedSuppressHandler);
        CommandManager.RemovePreviewCanExecuteHandler(window, PreviewCanExecuteSuppressHandler);

        if (_hostInputBindings != null)
        {
            foreach (var ib in _hostInputBindings)
            {
                window.InputBindings.Add(ib);

                if (_inputBindingCommandStates.TryGetValue(ib, out var state))
                {
                    if (state.CommandBinding != null)
                    {
                        BindingOperations.SetBinding(ib, InputBinding.CommandProperty, state.CommandBinding);
                    }
                    else if (state.CommandValue != null)
                    {
                        ib.Command = state.CommandValue;
                    }
                    else
                    {
                        ib.ClearValue(InputBinding.CommandProperty);
                    }
                }
            }

            _hostInputBindings = null;
            _inputBindingCommandStates.Clear();
        }

        if (_hostCommandBindings != null)
        {
            foreach (var cb in _hostCommandBindings)
            {
                window.CommandBindings.Add(cb);
            }

            _hostCommandBindings = null;
        }
    }

    private bool IsPartOfHost(DependencyObject d)
    {
        var current = d;
        while (current != null)
        {
            if (ReferenceEquals(current, _host))
            {
                return true;
            }

            current = GetParent(current);
        }

        return false;
    }

    private void HostAccessKeySuppressHandler(object sender, AccessKeyPressedEventArgs e)
    {
        var target = e.Target;
        if (target is null)
        {
            return;
        }

        if (IsPartOfHost(target))
        {
            return;
        }

        e.Target = null;
    }

    private void PreviewExecutedSuppressHandler(object sender, ExecutedRoutedEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && !IsPartOfHost(d))
        {
            e.Handled = true;
        }
    }

    private void PreviewCanExecuteSuppressHandler(object sender, CanExecuteRoutedEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && !IsPartOfHost(d))
        {
            e.CanExecute = false;
            e.Handled = true;
        }
    }

    private static DependencyObject? GetParent(DependencyObject d)
    {
        try
        {
            var p = VisualTreeHelper.GetParent(d);
            if (p != null)
            {
                return p;
            }

            var lp = LogicalTreeHelper.GetParent(d);
            if (lp != null)
            {
                return lp;
            }
        }
        catch
        {
            // ignored
        }

        if (d is FrameworkElement fe)
        {
            return fe.Parent ?? fe.TemplatedParent;
        }

        return null;
    }

    private sealed class FocusTarget(Window owner, IInputElement element)
    {
        private readonly object? _dataContext = (element as FrameworkElement)?.DataContext;
        private readonly object? _parameter = (element as ICommandSource)?.CommandParameter;

        public Window Owner { get; } = owner;

        public IInputElement Element { get; } = element;

        // A recycled row can still be visible in the same window with a different item.
        public bool IsCurrent() =>
            Element.Focusable
            && Element is DependencyObject target
            && Window.GetWindow(target) == Owner
            && ReferenceEquals((Element as FrameworkElement)?.DataContext, _dataContext)
            && ReferenceEquals((Element as ICommandSource)?.CommandParameter, _parameter)
            && (Element is not UIElement ui || (ui.IsVisible && IsInView(ui)));

        private static bool IsInView(UIElement element)
        {
            // Cached rows remain IsVisible. Focusing one outside the viewport would scroll it back.
            for (
                var parent = VisualTreeHelper.GetParent(element);
                parent != null;
                parent = VisualTreeHelper.GetParent(parent)
            )
            {
                if (parent is not ScrollContentPresenter viewport)
                {
                    continue;
                }

                var bounds = element
                    .TransformToAncestor(viewport)
                    .TransformBounds(new Rect(element.RenderSize));
                bounds.Intersect(new Rect(viewport.RenderSize));
                if (bounds.IsEmpty || bounds.Width == 0 || bounds.Height == 0)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private readonly record struct InputBindingCommandState(
        BindingBase? CommandBinding,
        ICommand? CommandValue
    );
}

#pragma warning restore IDE0008 // Use explicit type instead of 'var'
