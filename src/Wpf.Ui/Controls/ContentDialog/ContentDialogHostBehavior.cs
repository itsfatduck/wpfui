// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Data;

// ReSharper disable UnusedMember.Global
// ReSharper disable UnusedMember.Local
// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

#pragma warning disable IDE0008 // Use explicit type instead of 'var'

/// <summary>
/// Provides attached behavior helpers for dialog hosts implemented with <see cref="ContentPresenter"/>.
///
/// Exposes attached properties to enable the behavior on any <see cref="ContentPresenter"/>,
/// which will manage a <see cref="ContentDialogHostController"/> for runtime dialog lifecycle handling:
/// - monitor <see cref="ContentPresenter.ContentProperty"/> changes
/// - invoke controller callbacks when a dialog is added/removed
/// - propagate the <see cref="IsDisableSiblingsEnabledProperty"/> setting to the controller
///
/// Typical usage: attach `ContentDialogHostBehavior.IsEnabled="True"` to a <see cref="ContentPresenter"/>
/// placed in the window to enable dialog isolation behavior for dialogs injected into that presenter.
/// </summary>
public static class ContentDialogHostBehavior
{
    private static readonly DependencyProperty ObservedContentProperty = DependencyProperty.RegisterAttached(
        "ObservedContent",
        typeof(object),
        typeof(ContentDialogHostBehavior),
        new PropertyMetadata(null, OnObservedContentChanged)
    );

    /// <summary>
    /// Attached property that enables the behavior on a <see cref="ContentPresenter"/> when set to <see langword="true"/>.
    /// When enabled the behavior will create and manage an internal controller that reacts to Content changes.
    /// </summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(ContentDialogHostBehavior),
        new PropertyMetadata(false, OnIsEnabledChanged)
    );

    /// <summary>
    /// Attached property which controls whether sibling elements should be disabled while a dialog is active.
    /// The value is forwarded to the internal controller managed by the behavior.
    /// </summary>
    public static readonly DependencyProperty IsDisableSiblingsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsDisableSiblingsEnabled",
            typeof(bool),
            typeof(ContentDialogHostBehavior),
            new PropertyMetadata(false, OnIsDisableSiblingsEnabledChanged)
        );

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State",
        typeof(ContentDialogHostController),
        typeof(ContentDialogHostBehavior),
        new PropertyMetadata(null)
    );

    /// <summary>
    /// Helper for setting <see cref="IsEnabledProperty"/> on <paramref name="element"/>.
    /// </summary>
    /// <param name="element">
    /// <see cref="ContentPresenter"/> to set <see cref="IsEnabledProperty"/> on.
    /// </param>
    /// <param name="value">
    /// IsEnabled property value.
    /// </param>
    public static void SetIsEnabled(ContentPresenter element, bool value)
    {
        element.SetValue(IsEnabledProperty, value);
    }

    /// <summary>
    /// Helper for getting <see cref="IsEnabledProperty"/> from <paramref name="element"/>.
    /// </summary>
    /// <param name="element">
    /// <see cref="ContentPresenter"/> to read <see cref="IsEnabledProperty"/> from.
    /// </param>
    /// <returns>
    /// IsEnabled property value.
    /// </returns>
    [AttachedPropertyBrowsableForType(typeof(ContentPresenter))]
    public static bool GetIsEnabled(ContentPresenter element)
    {
        return (bool)element.GetValue(IsEnabledProperty);
    }

    /// <summary>
    /// Helper for setting <see cref="IsDisableSiblingsEnabledProperty"/> on <paramref name="element"/>.
    /// </summary>
    /// <param name="element"><see cref="ContentPresenter"/> to set <see cref="IsDisableSiblingsEnabledProperty"/> on.</param>
    /// <param name="value">IsDisableSiblingsEnabled property value.</param>
    public static void SetIsDisableSiblingsEnabled(ContentPresenter element, bool value)
    {
        element.SetValue(IsDisableSiblingsEnabledProperty, value);
    }

    /// <summary>
    /// Helper for getting <see cref="IsDisableSiblingsEnabledProperty"/> from <paramref name="element"/>.
    /// </summary>
    /// <param name="element"><see cref="ContentPresenter"/> to read <see cref="IsDisableSiblingsEnabledProperty"/> from.</param>
    /// <returns>IsDisableSiblingsEnabled property value.</returns>
    [AttachedPropertyBrowsableForType(typeof(ContentPresenter))]
    public static bool GetIsDisableSiblingsEnabled(ContentPresenter element)
    {
        return (bool)element.GetValue(IsDisableSiblingsEnabledProperty);
    }

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ContentPresenter presenter)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            var controller = new ContentDialogHostController(presenter)
            {
                IsDisableSiblingsEnabled = GetIsDisableSiblingsEnabled(presenter),
            };
            presenter.SetValue(StateProperty, controller);

            // A self binding observes replacements before Loaded without a long-lived descriptor
            // holding the presenter after its last dialog closes.
            _ = BindingOperations.SetBinding(
                presenter,
                ObservedContentProperty,
                new Binding
                {
                    RelativeSource = RelativeSource.Self,
                    Path = new PropertyPath(ContentPresenter.ContentProperty),
                    Mode = BindingMode.OneWay,
                }
            );
        }
        else
        {
            BindingOperations.ClearBinding(presenter, ObservedContentProperty);
            presenter.ClearValue(StateProperty);
        }
    }

    private static void OnIsDisableSiblingsEnabledChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e
    )
    {
        if (d.GetValue(StateProperty) is ContentDialogHostController controller)
        {
            controller.IsDisableSiblingsEnabled = (bool)e.NewValue;
        }
    }

    private static void OnObservedContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d.GetValue(StateProperty) is ContentDialogHostController controller)
        {
            controller.OnContentChanged(e.OldValue, e.NewValue);
        }
    }
}

#pragma warning restore IDE0008 // Use explicit type instead of 'var'
