// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Media.Animation;
using Wpf.Ui.Hardware;

namespace Wpf.Ui.Animations;

/// <summary>
/// Provides tools for <see cref="FrameworkElement"/> animation.
/// </summary>
/// <example>
/// <code lang="csharp">
/// TransitionAnimationProvider.ApplyTransition(MyFrameworkElement, Transition.FadeIn, 500);
/// </code>
/// </example>
public static class TransitionAnimationProvider
{
    private const double DecelerationRatio = 0.7D;

    /// <summary>
    /// Attempts to apply an animation effect while adding content to the frame.
    /// </summary>
    /// <param name="element">Currently rendered element.</param>
    /// <param name="type">Selected transition type.</param>
    /// <param name="duration">Transition duration.</param>
    /// <returns>Returns <see langword="true"/> if the transition was applied. Otherwise <see langword="false"/>.</returns>
    public static bool ApplyTransition(object? element, Transition type, int duration) =>
        ApplyTransition(element, type, duration, HandoffBehavior.SnapshotAndReplace, out _);

    internal static bool ApplyTransition(
        object? element,
        Transition type,
        int duration,
        HandoffBehavior handoff,
        out AnimationClock? fade
    )
    {
        fade = null;
        if (
            type == Transition.None
            || !HardwareAcceleration.IsSupported(RenderingTier.PartialAcceleration)
            || element is not UIElement uiElement
            || duration < 10
        )
        {
            return false;
        }

        duration = duration > 10000 ? 10000 : duration;

        var timespanDuration = new Duration(TimeSpan.FromMilliseconds(duration));

        if (
            type
            is Transition.FadeInWithSlide
                or Transition.SlideBottom
                or Transition.SlideRight
                or Transition.SlideLeft
        )
        {
            Slide(uiElement, type, timespanDuration, handoff);
        }
        else if (type != Transition.FadeIn)
        {
            return false;
        }

        if (type is Transition.FadeIn or Transition.FadeInWithSlide)
        {
            fade = FadeInTransition(uiElement, timespanDuration, handoff);
        }

        return true;
    }

    private static AnimationClock FadeInTransition(
        UIElement animatedUiElement,
        Duration duration,
        HandoffBehavior handoff
    )
    {
        var opacityDoubleAnimation = new DoubleAnimation
        {
            Duration = duration,
            DecelerationRatio = DecelerationRatio,
            From = 0.0,
        };

        if (handoff == HandoffBehavior.Compose)
        {
            opacityDoubleAnimation.FillBehavior = FillBehavior.Stop;
        }
        else
        {
            opacityDoubleAnimation.To = 1.0;
        }

        AnimationClock clock = opacityDoubleAnimation.CreateClock();
        animatedUiElement.ApplyAnimationClock(UIElement.OpacityProperty, clock, handoff);
        return clock;
    }

    private static void Slide(UIElement element, Transition type, Duration duration, HandoffBehavior handoff)
    {
        var transform = element.RenderTransform as TranslateTransform;
        if (transform is null || transform.IsFrozen)
        {
            transform = transform?.Clone() ?? new TranslateTransform();
            element.SetCurrentValue(UIElement.RenderTransformProperty, transform);
        }

        if (
            handoff == HandoffBehavior.SnapshotAndReplace
            && element.RenderTransformOrigin != new Point(0.5, 0.5)
        )
        {
            element.SetCurrentValue(UIElement.RenderTransformOriginProperty, new Point(0.5, 0.5));
        }

        var slide = new DoubleAnimation
        {
            Duration = duration,
            DecelerationRatio = DecelerationRatio,
            From = type switch
            {
                Transition.SlideRight => 50,
                Transition.SlideLeft => -50,
                _ => 30,
            },
            To = 0,
        };
        DependencyProperty axis = type is Transition.SlideLeft or Transition.SlideRight
            ? TranslateTransform.XProperty
            : TranslateTransform.YProperty;
        transform.BeginAnimation(axis, slide);
    }
}
