// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

namespace Wpf.Ui.Extensions;

internal static class UiElementExtensions
{
    internal static bool CanResize(this Window window) =>
        window.WindowState == WindowState.Normal
        && window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;

    /// <summary>
    /// Do not call it outside of NCHITTEST, NCLBUTTONUP, NCLBUTTONDOWN messages!
    /// </summary>
    /// <returns><see langword="true" /> if mouse is over the element. <see langword="false" /> otherwise.</returns>
    public static bool IsMouseOverElement(this UIElement element, IntPtr lParam)
    {
        try
        {
            // Ensure the visual is connected to a presentation source (needed for PointFromScreen).
            if (PresentationSource.FromVisual(element) == null)
            {
                return false;
            }

            long position = lParam.ToInt64();
            var mousePosition = new Point(unchecked((short)position), unchecked((short)(position >> 16)));

            // If element is Panel, check if children at mousePosition is with IsHitTestVisible false.
            return new Rect(default, element.RenderSize).Contains(element.PointFromScreen(mousePosition))
                && element.IsHitTestVisible
                && (
                    element is not System.Windows.Controls.Panel panel
                    || IsChildHitTestVisibleAtPointFromScreen(panel, mousePosition)
                );
        }
        catch
        {
            return false;
        }
    }

    private static bool IsChildHitTestVisibleAtPointFromScreen(
        System.Windows.Controls.Panel panel,
        Point mousePosition
    )
    {
        foreach (UIElement child in panel.Children)
        {
            if (new Rect(default, child.RenderSize).Contains(child.PointFromScreen(mousePosition)))
            {
                return child.IsHitTestVisible;
            }
        }

        return false;
    }
}
