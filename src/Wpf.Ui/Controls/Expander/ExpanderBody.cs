// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Wpf.Ui.Controls;

internal static class ExpanderBody
{
    /// <summary>Identifies the IsExpanded dependency property for the target state.</summary>
    public static readonly DependencyProperty IsExpandedProperty = DependencyProperty.RegisterAttached(
        "IsExpanded",
        typeof(bool),
        typeof(ExpanderBody),
        new PropertyMetadata(false, OnIsExpandedChanged)
    );

    /// <summary>Identifies the IsMotionEnabled dependency property for the header's motion setting.</summary>
    public static readonly DependencyProperty IsMotionEnabledProperty = DependencyProperty.RegisterAttached(
        "IsMotionEnabled",
        typeof(bool),
        typeof(ExpanderBody),
        new PropertyMetadata(true, OnIsMotionEnabledChanged)
    );

    /// <summary>Identifies the SlideOffset dependency property (0 open, 1 closed).</summary>
    public static readonly DependencyProperty SlideOffsetProperty = DependencyProperty.RegisterAttached(
        "SlideOffset",
        typeof(double),
        typeof(ExpanderBody),
        new PropertyMetadata(1.0)
    );

    /// <summary>Identifies the SlideClock dependency property for the current transition.</summary>
    private static readonly DependencyProperty SlideClockProperty = DependencyProperty.RegisterAttached(
        "SlideClock",
        typeof(AnimationClock),
        typeof(ExpanderBody)
    );

    public static bool GetIsExpanded(Border body)
    {
        return (bool)body.GetValue(IsExpandedProperty);
    }

    public static void SetIsExpanded(Border body, bool value)
    {
        body.SetValue(IsExpandedProperty, value);
    }

    public static bool GetIsMotionEnabled(Border body)
    {
        return (bool)body.GetValue(IsMotionEnabledProperty);
    }

    public static void SetIsMotionEnabled(Border body, bool value)
    {
        body.SetValue(IsMotionEnabledProperty, value);
    }

    public static double GetSlideOffset(Border body)
    {
        return (double)body.GetValue(SlideOffsetProperty);
    }

    public static void SetSlideOffset(Border body, double value)
    {
        body.SetValue(SlideOffsetProperty, value);
    }

    private static void OnIsExpandedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var body = (Border)d;
        bool opening = (bool)e.NewValue;
        double start = GetSlideOffset(body);
        double end = opening ? 0.0 : 1.0;
        if (!body.IsLoaded || !GetIsMotionEnabled(body) || start == end)
        {
            Settle(body);
            return;
        }

        KeySpline spline = opening ? new KeySpline(0, 0, 0, 1) : new KeySpline(1, 1, 0, 1);
        var slide = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(opening ? 333 : 200),
            KeyFrames =
            {
                new DiscreteDoubleKeyFrame(start, TimeSpan.Zero),
                new SplineDoubleKeyFrame(end, TimeSpan.FromMilliseconds(opening ? 333 : 167), spline),
            },
        };

        // Keep the body visible until the closing slide finishes, including its first tick.
        DetachSlide(body);
        SetSlideOffset(body, end);
        AnimationClock clock = Motion.Animate(body, slide, SlideOffsetProperty);
        body.SetValue(SlideClockProperty, clock);
        body.Unloaded += OnUnloaded;
        clock.Completed += (_, _) =>
        {
            if (body.GetValue(SlideClockProperty) == clock)
            {
                Settle(body);
            }
        };
        body.SetCurrentValue(UIElement.VisibilityProperty, Visibility.Visible);
    }

    private static void OnIsMotionEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false)
        {
            Settle((Border)d);
        }
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        Settle((Border)sender);
    }

    private static void Settle(Border body)
    {
        DetachSlide(body);
        bool expanded = GetIsExpanded(body);
        SetSlideOffset(body, expanded ? 0.0 : 1.0);
        body.SetCurrentValue(
            UIElement.VisibilityProperty,
            expanded ? Visibility.Visible : Visibility.Collapsed
        );
    }

    private static void DetachSlide(Border body)
    {
        if (body.GetValue(SlideClockProperty) is AnimationClock)
        {
            body.Unloaded -= OnUnloaded;
            body.ClearValue(SlideClockProperty);
            body.BeginAnimation(SlideOffsetProperty, null);
        }
    }
}
