// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Wpf.Ui.Controls;

internal sealed class ScrollBarPanel : Grid
{
    public static readonly DependencyProperty IsExpandedProperty = DependencyProperty.Register(
        nameof(IsExpanded),
        typeof(bool),
        typeof(ScrollBarPanel),
        new PropertyMetadata(false, OnIsExpandedChanged)
    );

    public static readonly DependencyProperty IsTrackVisibleProperty = DependencyProperty.Register(
        nameof(IsTrackVisible),
        typeof(bool),
        typeof(ScrollBarPanel),
        new PropertyMetadata(true, OnIsTrackVisibleChanged)
    );

    static ScrollBarPanel()
    {
        Motion.IsEnabledProperty.OverrideMetadata(
            typeof(ScrollBarPanel),
            new FrameworkPropertyMetadata(OnIsEnabledChanged)
        );
    }

    public ScrollBarPanel()
    {
        Loaded += (_, _) => Settle();
        Unloaded += (_, _) => Settle();
    }

    public Duration TransitionDuration { get; set; } = TimeSpan.FromMilliseconds(167);

    public bool IsExpanded
    {
        get => (bool)GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    public bool IsTrackVisible
    {
        get => (bool)GetValue(IsTrackVisibleProperty);
        set => SetValue(IsTrackVisibleProperty, value);
    }

    private static void OnIsExpandedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var panel = (ScrollBarPanel)sender;
        panel.UpdateChrome(panel.IsLoaded && Motion.GetIsEnabled(panel));
    }

    private static void OnIsTrackVisibleChanged(
        DependencyObject sender,
        DependencyPropertyChangedEventArgs args
    )
    {
        var panel = (ScrollBarPanel)sender;
        panel.UpdateTrack(panel.IsLoaded && Motion.GetIsEnabled(panel));
    }

    private static void OnIsEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.NewValue is false)
        {
            ((ScrollBarPanel)sender).Settle();
        }
    }

    private void Settle()
    {
        UpdateChrome(false);
        UpdateTrack(false);
    }

    private void UpdateTrack(bool animate)
    {
        if (TemplatedParent is ScrollBar { Track: { } track })
        {
            Transition(track, OpacityProperty, IsTrackVisible ? 1 : 0, animate);
        }
    }

    private void UpdateChrome(bool animate)
    {
        foreach (UIElement part in Children)
        {
            if (part is not Track)
            {
                Transition(part, OpacityProperty, IsExpanded ? 1 : 0, animate);
            }
        }

        if (
            TemplatedParent is ScrollBar { Track.Thumb: { } thumb } bar
            && thumb.Template?.FindName("Indicator", thumb) is Border indicator
        )
        {
            if (indicator.RenderTransform is not ScaleTransform scale)
            {
                indicator.RenderTransform = scale = new ScaleTransform();
            }

            DependencyProperty axis =
                bar.Orientation == Orientation.Vertical
                    ? ScaleTransform.ScaleXProperty
                    : ScaleTransform.ScaleYProperty;
            Transition(scale, axis, IsExpanded ? 1 : 0.75, animate);
        }
    }

    private void Transition<T>(T target, DependencyProperty property, double end, bool animate)
        where T : DependencyObject, IAnimatable
    {
        var value = (double)target.GetValue(property);
        if (value == end && !target.HasAnimatedProperties)
        {
            return;
        }

        target.SetValue(property, end);
        if (
            animate
            && value != end
            && TransitionDuration.HasTimeSpan
            && TransitionDuration.TimeSpan > TimeSpan.Zero
        )
        {
            Motion.Animate(target, new DoubleAnimation(value, end, TransitionDuration), property);
        }
        else
        {
            target.BeginAnimation(property, null);
        }
    }
}
