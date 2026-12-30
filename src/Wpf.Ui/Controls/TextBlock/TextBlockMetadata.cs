// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using WpfTextBlock = System.Windows.Controls.TextBlock;

namespace Wpf.Ui.Controls;

internal static class TextBlockMetadata
{
    static TextBlockMetadata()
    {
        WpfTextBlock.FontSizeProperty.OverrideMetadata(
            typeof(WpfTextBlock),
            new FrameworkPropertyMetadata(14d, null, static (d, value) =>
                CoerceTypography(d, WpfTextBlock.FontSizeProperty, value)
            )
        );

        WpfTextBlock.FontWeightProperty.OverrideMetadata(
            typeof(WpfTextBlock),
            new FrameworkPropertyMetadata(FontWeights.Regular, null, static (d, value) =>
                CoerceTypography(d, WpfTextBlock.FontWeightProperty, value)
            )
        );

        WpfTextBlock.ForegroundProperty.OverrideMetadata(
            typeof(WpfTextBlock),
            new FrameworkPropertyMetadata(Brushes.Black, null, static (d, value) =>
                d.GetValue(TextBlock.AppearanceForegroundProperty) as Brush ?? value as Brush ?? Brushes.Black
            )
        );
    }

    public static void Initialize() { }

    private static object CoerceTypography(DependencyObject d, DependencyProperty property, object value)
    {
        if (d.GetValue(TextBlock.FontTypographyStyleProperty) is not Style style)
        {
            return value;
        }

        for (Style? current = style; current is not null; current = current.BasedOn)
        {
            for (int index = current.Setters.Count - 1; index >= 0; index--)
            {
                if (current.Setters[index] is Setter setter && setter.Property == property)
                {
                    object candidate = setter.Value;
                    return property.IsValidValue(candidate) ? candidate : value;
                }
            }
        }

        return value;
    }
}
