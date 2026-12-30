// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Documents;

namespace Wpf.Ui.Controls;

internal sealed class CardControlPanel : Panel
{
    private const double MinimumHeaderWidthInEms = 12;
    private const double RowSpacing = 8;

    private bool _stacked;

    private UIElement Icon => InternalChildren[0];

    private UIElement Header => InternalChildren[1];

    private FrameworkElement Content => (FrameworkElement)InternalChildren[2];

    private double HeaderRowHeight => Math.Max(Icon.DesiredSize.Height, Header.DesiredSize.Height);

    private double StackedContentWidth => Content.DesiredSize.Width - Content.Margin.Left;

    protected override Size MeasureOverride(Size availableSize)
    {
        var auto = new Size(double.PositiveInfinity, availableSize.Height);
        Icon.Measure(auto);
        Content.Measure(auto);

        double headerWidth = Math.Max(0, availableSize.Width - Icon.DesiredSize.Width);
        double inlineWidth = Math.Max(0, headerWidth - Content.DesiredSize.Width);

        // Short labels can still fit beside the editor, even below the wrapping threshold.
        _stacked = false;
        if (StackedContentWidth > 0 && inlineWidth < MinimumHeaderWidthInEms * TextElement.GetFontSize(this))
        {
            Header.Measure(new Size(headerWidth, availableSize.Height));
            _stacked = Header.DesiredSize.Width > inlineWidth;
        }

        if (_stacked)
        {
            if (StackedContentWidth > availableSize.Width)
            {
                Content.Measure(new Size(availableSize.Width + Content.Margin.Left, availableSize.Height));
            }

            double width = Icon.DesiredSize.Width + Math.Max(Header.DesiredSize.Width, StackedContentWidth);
            return new Size(
                Math.Min(availableSize.Width, width),
                HeaderRowHeight + RowSpacing + Content.DesiredSize.Height
            );
        }

        Header.Measure(new Size(inlineWidth, availableSize.Height));
        return new Size(
            Icon.DesiredSize.Width + Header.DesiredSize.Width + Content.DesiredSize.Width,
            Math.Max(HeaderRowHeight, Content.DesiredSize.Height)
        );
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double iconWidth = Icon.DesiredSize.Width;
        double contentWidth = Content.DesiredSize.Width;
        double headerWidth = Math.Max(0, finalSize.Width - iconWidth - (_stacked ? 0 : contentWidth));
        double rowHeight = _stacked ? HeaderRowHeight : finalSize.Height;
        Icon.Arrange(new Rect(0, 0, iconWidth, rowHeight));
        Header.Arrange(new Rect(iconWidth, 0, headerWidth, rowHeight));

        double x = finalSize.Width - contentWidth;
        if (_stacked)
        {
            // Align to the label without its inline gap. Wide editors can use the icon column too.
            x = Math.Min(iconWidth - Content.Margin.Left, x);
            Content.Arrange(new Rect(x, rowHeight + RowSpacing, contentWidth, Content.DesiredSize.Height));
        }
        else
        {
            Content.Arrange(new Rect(x, 0, contentWidth, finalSize.Height));
        }

        return finalSize;
    }
}
