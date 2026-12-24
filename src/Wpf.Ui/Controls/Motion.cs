// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Media.Animation;

namespace Wpf.Ui.Controls;

/// <summary>Controls optional transitions for this element and its descendants.</summary>
public static class Motion
{
    /// <summary>Identifies the inheritable IsEnabled attached property.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(Motion),
        new FrameworkPropertyMetadata(
            true,
            FrameworkPropertyMetadataOptions.Inherits
                | FrameworkPropertyMetadataOptions.OverridesInheritanceBehavior
        )
    );

    /// <summary>Gets whether the element should animate state changes.</summary>
    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    /// <summary>Sets the motion preference for this element and its descendants.</summary>
    public static void SetIsEnabled(DependencyObject element, bool value) =>
        element.SetValue(IsEnabledProperty, value);

    internal static AnimationClock Animate(
        IAnimatable target,
        DoubleAnimationBase animation,
        params ReadOnlySpan<DependencyProperty> properties
    )
    {
        animation.SetCurrentValue(Timeline.FillBehaviorProperty, FillBehavior.Stop);
        AnimationClock clock = animation.CreateClock();
        foreach (DependencyProperty property in properties)
        {
            target.ApplyAnimationClock(property, clock);
        }

        if (clock.Controller is { } controller)
        {
            // Show the start value immediately, then start timing at the next tick to exclude idle time.
            controller.SeekAlignedToLastTick(TimeSpan.Zero, TimeSeekOrigin.BeginTime);
            controller.Begin();
        }

        return clock;
    }
}
