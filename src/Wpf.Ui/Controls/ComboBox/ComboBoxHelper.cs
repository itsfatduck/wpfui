// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;

namespace Wpf.Ui.Controls;

/// <summary>Optional hint text for the default <see cref="ComboBox"/> template.</summary>
public static class ComboBoxHelper
{
    /// <summary>Identifies the PlaceholderText attached property.</summary>
    public static readonly DependencyProperty PlaceholderTextProperty = DependencyProperty.RegisterAttached(
        "PlaceholderText",
        typeof(string),
        typeof(ComboBoxHelper),
        new PropertyMetadata(null)
    );

    /// <summary>Gets the hint shown when no item or text is present.</summary>
    public static string? GetPlaceholderText(ComboBox element) =>
        (string?)element.GetValue(PlaceholderTextProperty);

    /// <summary>Sets the hint without adding an item or changing the current selection.</summary>
    public static void SetPlaceholderText(ComboBox element, string? value) =>
        element.SetValue(PlaceholderTextProperty, value);
}
