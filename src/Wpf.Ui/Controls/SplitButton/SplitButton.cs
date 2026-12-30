// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

/// <summary>
/// Represents a button with two parts that can be invoked separately. One part behaves like a standard button and the other part invokes a flyout.
/// </summary>
[TemplatePart(Name = TemplateElementToggle, Type = typeof(Border))]
[TemplatePart(Name = TemplateElementToggleButton, Type = typeof(ToggleButton))]
public class SplitButton : Button
{
    private const string TemplateElementToggle = "PART_Toggle";

    /// <summary>
    /// Template element represented by the <c>ToggleButton</c> name.
    /// </summary>
    private const string TemplateElementToggleButton = "PART_ToggleButton";

    private ContextMenu? _contextMenu;

    /// <summary>
    /// Gets or sets control responsible for toggling the drop-down button.
    /// </summary>
    protected ToggleButton? SplitButtonToggleButton { get; set; }

    private Border? _splitButtonToggleBorder;

    /// <summary>Identifies the <see cref="Flyout"/> dependency property.</summary>
    public static readonly DependencyProperty FlyoutProperty = DependencyProperty.Register(
        nameof(Flyout),
        typeof(object),
        typeof(SplitButton),
        new PropertyMetadata(null, OnFlyoutChanged)
    );

    /// <summary>Identifies the <see cref="IsDropDownOpen"/> dependency property.</summary>
    public static readonly DependencyProperty IsDropDownOpenProperty = DependencyProperty.Register(
        nameof(IsDropDownOpen),
        typeof(bool),
        typeof(SplitButton),
        new PropertyMetadata(false, OnIsDropDownOpenChanged)
    );

    /// <summary>
    /// Gets or sets the flyout associated with this button.
    /// </summary>
    [Bindable(true)]
    public object? Flyout
    {
        get => GetValue(FlyoutProperty);
        set => SetValue(FlyoutProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the drop-down for a button is currently open.
    /// </summary>
    /// <returns>
    /// <see langword="true" /> if the drop-down is open; otherwise, <see langword="false" />. The default is <see langword="false" />.</returns>
    [Bindable(true)]
    [Browsable(false)]
    [Category("Appearance")]
    public bool IsDropDownOpen
    {
        get => (bool)GetValue(IsDropDownOpenProperty);
        set => SetValue(IsDropDownOpenProperty, value);
    }

    public SplitButton()
    {
        Unloaded += static (sender, _) =>
        {
            var self = (SplitButton)sender;
            self.SetContextMenu(null);
            self.ReleaseTemplateResources();
        };
        Loaded += static (sender, _) =>
        {
            var self = (SplitButton)sender;
            self.SetContextMenu(self.Flyout as ContextMenu);
            self.AttachToggleButtonClick();
        };
    }

    private void AttachToggleButtonClick()
    {
        if (SplitButtonToggleButton != null)
        {
            SplitButtonToggleButton.PreviewMouseLeftButtonUp -=
                OnSplitButtonToggleButtonOnPreviewMouseLeftButtonUp;
            SplitButtonToggleButton.PreviewMouseLeftButtonUp +=
                OnSplitButtonToggleButtonOnPreviewMouseLeftButtonUp;
        }
    }

    private static void OnFlyoutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SplitButton dropDownButton)
        {
            dropDownButton.OnFlyoutChanged(e.NewValue);
        }
    }

    /// <summary>This method is invoked when the <see cref="FlyoutProperty"/> changes.</summary>
    /// <param name="value">The new value of <see cref="FlyoutProperty"/>.</param>
    protected virtual void OnFlyoutChanged(object value)
    {
        if (IsLoaded)
        {
            SetContextMenu(value as ContextMenu);
        }
    }

    private void SetContextMenu(ContextMenu? menu)
    {
        if (_contextMenu == menu)
        {
            return;
        }

        ContextMenu? previous = _contextMenu;
        if (previous != null)
        {
            previous.Opened -= OnContextMenuOpened;
            previous.Closed -= OnContextMenuClosed;
        }

        _contextMenu = menu;
        if (menu != null)
        {
            menu.Opened += OnContextMenuOpened;
            menu.Closed += OnContextMenuClosed;
        }

        if (previous?.PlacementTarget == this)
        {
            if (previous.IsOpen)
            {
                previous.SetCurrentValue(ContextMenu.IsOpenProperty, false);
            }

            if (_contextMenu != previous && previous.PlacementTarget == this)
            {
                previous.InvalidateProperty(ContextMenu.PlacementTargetProperty);
            }
        }

        UpdateDropDownState();
    }

    private void UpdateDropDownState()
    {
        bool isOpen = _contextMenu is { IsOpen: true } && _contextMenu.PlacementTarget == this;
        if (IsDropDownOpen != isOpen)
        {
            SetCurrentValue(IsDropDownOpenProperty, isOpen);
        }
    }

    private static void OnIsDropDownOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SplitButton dropDownButton)
        {
            dropDownButton.OnIsDropDownOpenChanged(e.NewValue is bool boolVal && boolVal);
        }
    }

    protected virtual void OnContextMenuClosed(object sender, RoutedEventArgs e) => UpdateDropDownState();

    protected virtual void OnContextMenuOpened(object sender, RoutedEventArgs e) => UpdateDropDownState();

    /// <summary>This method is invoked when the <see cref="IsDropDownOpenProperty"/> changes.</summary>
    /// <param name="currentValue">The new value of <see cref="IsDropDownOpenProperty"/>.</param>
    protected virtual void OnIsDropDownOpenChanged(bool currentValue) { }

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        if (SplitButtonToggleButton != null)
        {
            ReleaseTemplateResources();
        }

        base.OnApplyTemplate();
        SplitButtonToggleButton = GetTemplateChild(TemplateElementToggleButton) as ToggleButton;
        _splitButtonToggleBorder = GetTemplateChild(TemplateElementToggle) as Border;
        AttachToggleButtonClick();
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.SystemKey == Key.Down && TryOpenMenu())
        {
            e.Handled = true;
            return;
        }

        // A popup can fail to acquire keyboard focus, leaving the primary action focused.
        if (IsKeyboardFocused && _contextMenu is { IsOpen: true } menu && menu.PlacementTarget == this)
        {
            if (e.Key == Key.Escape)
            {
                menu.SetCurrentValue(ContextMenu.IsOpenProperty, false);
                e.Handled = true;
                return;
            }

            if (e.Key is Key.Enter or Key.Space)
            {
                e.Handled = true;
                return;
            }
        }

        base.OnKeyDown(e);
    }

    /// <summary>
    /// Triggered when the control is unloaded. Releases resource bindings.
    /// </summary>
    protected virtual void ReleaseTemplateResources()
    {
        if (SplitButtonToggleButton != null)
        {
            SplitButtonToggleButton.PreviewMouseLeftButtonUp -=
                OnSplitButtonToggleButtonOnPreviewMouseLeftButtonUp;
        }
    }

    private void OnSplitButtonToggleButtonOnPreviewMouseLeftButtonUp(object sender, MouseEventArgs e)
    {
        if (_splitButtonToggleBorder is null)
        {
            return;
        }

        // Ensure mouse up actually happened inside the toggler, and not outside.
        Point position = e.GetPosition(_splitButtonToggleBorder);
        HitTestResult? hitTestResult = VisualTreeHelper.HitTest(_splitButtonToggleBorder, position);
        if (hitTestResult?.VisualHit == null)
        {
            return;
        }

        TryOpenMenu();
    }

    private bool TryOpenMenu()
    {
        if (!IsEnabled || _contextMenu is not { IsOpen: false } menu)
        {
            return false;
        }

        menu.SetCurrentValue(MinWidthProperty, ActualWidth);
        menu.SetCurrentValue(ContextMenu.PlacementTargetProperty, this);
        menu.SetCurrentValue(ContextMenu.PlacementProperty, PlacementMode.Bottom);
        menu.SetCurrentValue(ContextMenu.IsOpenProperty, true);
        return true;
    }
}
