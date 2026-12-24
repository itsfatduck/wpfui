// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Input;

namespace Wpf.Ui.Controls;

internal sealed class FocusTarget(Window owner, IInputElement element)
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
            DependencyObject? parent = VisualTreeHelper.GetParent(element);
            parent != null;
            parent = VisualTreeHelper.GetParent(parent)
        )
        {
            if (parent is not ScrollContentPresenter viewport)
            {
                continue;
            }

            Rect bounds = element.TransformToAncestor(viewport).TransformBounds(new Rect(element.RenderSize));
            bounds.Intersect(new Rect(viewport.RenderSize));
            if (bounds.IsEmpty || bounds.Width == 0 || bounds.Height == 0)
            {
                return false;
            }
        }

        return true;
    }
}
