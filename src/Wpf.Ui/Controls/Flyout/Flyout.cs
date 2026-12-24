// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls.Primitives;
using System.Windows.Input;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

/// <summary>
/// Represents a control that creates a pop-up window that displays information for an element in the interface.
/// </summary>
[TemplatePart(Name = "PART_Popup", Type = typeof(System.Windows.Controls.Primitives.Popup))]
public class Flyout : System.Windows.Controls.ContentControl
{
    private const string ElementPopup = "PART_Popup";

    private Popup? _popup;
    private FocusTarget? _caller;

    /// <summary>Identifies the <see cref="IsOpen"/> dependency property.</summary>
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
        nameof(IsOpen),
        typeof(bool),
        typeof(Flyout),
        new PropertyMetadata(false)
    );

    /// <summary>Identifies the <see cref="Placement"/> dependency property.</summary>
    public static readonly DependencyProperty PlacementProperty = DependencyProperty.Register(
        nameof(Placement),
        typeof(PlacementMode),
        typeof(Flyout),
        new PropertyMetadata(PlacementMode.Top)
    );

    /// <summary>Identifies the <see cref="Opened"/> routed event.</summary>
    public static readonly RoutedEvent OpenedEvent = EventManager.RegisterRoutedEvent(
        nameof(Opened),
        RoutingStrategy.Bubble,
        typeof(TypedEventHandler<Flyout, RoutedEventArgs>),
        typeof(Flyout)
    );

    /// <summary>Identifies the <see cref="Closed"/> routed event.</summary>
    public static readonly RoutedEvent ClosedEvent = EventManager.RegisterRoutedEvent(
        nameof(Closed),
        RoutingStrategy.Bubble,
        typeof(TypedEventHandler<Flyout, RoutedEventArgs>),
        typeof(Flyout)
    );

    /// <summary>
    /// Gets or sets a value indicating whether a <see cref="Flyout" /> is visible.
    /// </summary>
    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>
    /// Event triggered when <see cref="Flyout" /> is opened.
    /// </summary>
    public event TypedEventHandler<Flyout, RoutedEventArgs> Opened
    {
        add => AddHandler(OpenedEvent, value);
        remove => RemoveHandler(OpenedEvent, value);
    }

    /// <summary>
    /// Event triggered when <see cref="Flyout" /> is opened.
    /// </summary>
    public event TypedEventHandler<Flyout, RoutedEventArgs> Closed
    {
        add => AddHandler(ClosedEvent, value);
        remove => RemoveHandler(ClosedEvent, value);
    }

    /// <summary>
    /// Gets or sets the orientation of the <see cref="Flyout" /> control when the control opens,
    /// and specifies the behavior of the <see cref="T:System.Windows.Controls.Primitives.Popup" />
    /// control when it overlaps screen boundaries.
    /// </summary>
    [Bindable(true)]
    [Category("Layout")]
    public PlacementMode Placement
    {
        get => (PlacementMode)GetValue(PlacementProperty);
        set => SetValue(PlacementProperty, value);
    }

    /// <summary>
    /// Invoked whenever application code or an internal process,
    /// such as a rebuilding layout pass, calls the ApplyTemplate method.
    /// </summary>
    public override void OnApplyTemplate()
    {
        if (_popup is not null)
        {
            _popup.Opened -= OnPopupOpened;
            _popup.Closed -= OnPopupClosed;
            if (_popup.Child is UIElement child)
            {
                child.KeyDown -= OnPopupKeyDown;
            }
        }

        base.OnApplyTemplate();

        _popup = GetTemplateChild(ElementPopup) as Popup;
        if (_popup is null)
        {
            ClearCaller();
            return;
        }

        _popup.Opened += OnPopupOpened;
        _popup.Closed += OnPopupClosed;
        if (_popup.Child is UIElement root)
        {
            root.KeyDown += OnPopupKeyDown;
        }
    }

    public void Show()
    {
        if (!IsOpen)
        {
            SetCurrentValue(IsOpenProperty, true);
        }
    }

    public void Hide()
    {
        if (IsOpen)
        {
            SetCurrentValue(IsOpenProperty, false);
        }
    }

    protected virtual void OnPopupOpened(object? sender, EventArgs e)
    {
        if (
            _popup?.Child is { IsKeyboardFocusWithin: false } child
            && Window.GetWindow(this) is { IsActive: true } owner
        )
        {
            IInputElement? focused = Keyboard.FocusedElement;
            if (focused is FrameworkElement caller && caller != owner && Window.GetWindow(caller) == owner)
            {
                ClearCaller();
                _caller = new FocusTarget(owner, caller);
                caller.Unloaded += OnCallerUnloaded;
                caller.KeyDown += OnPopupKeyDown;
            }

            // Moving focus out of an unrelated editor can commit a pending LostFocus binding.
            if (
                ReferenceEquals(focused, TemplatedParent)
                || focused is not (TextBoxBase { IsReadOnly: false } or System.Windows.Controls.PasswordBox)
            )
            {
                _ = child.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            }
        }

        RaiseEvent(new RoutedEventArgs(OpenedEvent, this));
    }

    protected virtual void OnPopupClosed(object? sender, EventArgs e)
    {
        FocusTarget? caller = _caller;
        ClearCaller();
        Hide();
        if (
            caller is { Owner.IsActive: true, Element.IsEnabled: true }
            && Window.GetWindow(this) == caller.Owner
            && caller.IsCurrent()
            && (
                Keyboard.FocusedElement is null
                || Keyboard.FocusedElement == caller.Owner
                || _popup?.Child?.IsKeyboardFocusWithin == true
            )
        )
        {
            _ = caller.Element.Focus();
        }

        RaiseEvent(new RoutedEventArgs(ClosedEvent, this));
    }

    private void OnCallerUnloaded(object sender, RoutedEventArgs e) => ClearCaller();

    private void ClearCaller()
    {
        if (_caller?.Element is FrameworkElement caller)
        {
            caller.Unloaded -= OnCallerUnloaded;
            caller.KeyDown -= OnPopupKeyDown;
        }

        _caller = null;
    }

    private void OnPopupKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsOpen)
        {
            e.Handled = true;
            Hide();
        }
    }
}
