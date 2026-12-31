// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Wpf.Ui.Controls;

internal sealed class TreeViewChevron : Grid
{
    public static readonly DependencyProperty IsCheckedProperty = DependencyProperty.Register(
        nameof(IsChecked),
        typeof(bool?),
        typeof(TreeViewChevron),
        new PropertyMetadata(false, OnIsCheckedChanged)
    );

    private readonly RotateTransform _rotation = new();

    static TreeViewChevron()
    {
        Motion.IsEnabledProperty.OverrideMetadata(
            typeof(TreeViewChevron),
            new FrameworkPropertyMetadata(OnIsEnabledChanged)
        );
    }

    public TreeViewChevron()
    {
        RenderTransform = _rotation;
        Unloaded += (_, _) => StopRotation();
    }

    public bool? IsChecked
    {
        get => (bool?)GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    private static void OnIsCheckedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var chevron = (TreeViewChevron)sender;
        RotateTransform rotation = chevron._rotation;
        double start = rotation.Angle;
        double end = args.NewValue is true ? 90 : 0;

        // FillBehavior.Stop restores the local angle. SetCurrentValue is lost on the first tick.
        rotation.Angle = end;
        if (chevron.IsLoaded && Motion.GetIsEnabled(chevron) && start != end)
        {
            Motion.Animate(
                rotation,
                new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(160)),
                RotateTransform.AngleProperty
            );
        }
        else
        {
            chevron.StopRotation();
        }
    }

    private static void OnIsEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.NewValue is false)
        {
            ((TreeViewChevron)sender).StopRotation();
        }
    }

    private void StopRotation() => _rotation.BeginAnimation(RotateTransform.AngleProperty, null);
}
