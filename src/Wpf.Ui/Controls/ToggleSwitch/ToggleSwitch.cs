// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Wpf.Ui.Controls;

/// <summary>
/// Use <see cref="ToggleSwitch"/> to present users with two mutually exclusive options (like on/off).
/// </summary>
public class ToggleSwitch : System.Windows.Controls.Primitives.ToggleButton
{
    static ToggleSwitch()
    {
        IsCheckedProperty.OverrideMetadata(
            typeof(ToggleSwitch),
            new FrameworkPropertyMetadata(OnIsCheckedChanged)
        );
        Motion.IsEnabledProperty.OverrideMetadata(
            typeof(ToggleSwitch),
            new FrameworkPropertyMetadata(OnIsEnabledChanged)
        );
        IsEnabledProperty.OverrideMetadata(
            typeof(ToggleSwitch),
            new FrameworkPropertyMetadata(OnIsEnabledChanged)
        );
    }

    /// <summary>Initializes a new instance of the <see cref="ToggleSwitch"/> class.</summary>
    public ToggleSwitch()
    {
        Unloaded += OnUnloaded;
    }

    /// <summary>Identifies the <see cref="OffContent"/> dependency property.</summary>
    public static readonly DependencyProperty OffContentProperty = DependencyProperty.Register(
        nameof(OffContent),
        typeof(object),
        typeof(ToggleSwitch),
        new PropertyMetadata(null)
    );

    /// <summary>Identifies the <see cref="OnContent"/> dependency property.</summary>
    public static readonly DependencyProperty OnContentProperty = DependencyProperty.Register(
        nameof(OnContent),
        typeof(object),
        typeof(ToggleSwitch),
        new PropertyMetadata(null)
    );

    /// <summary>Identifies the <see cref="LabelPosition"/> dependency property.</summary>
    public static readonly DependencyProperty LabelPositionProperty = DependencyProperty.Register(
        nameof(LabelPosition),
        typeof(ElementPlacement),
        typeof(ToggleSwitch),
        new FrameworkPropertyMetadata(
            ElementPlacement.Right,
            FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsMeasure
        )
    );

    /// <summary>
    /// Gets or sets the content that should be displayed when the <see cref="ToggleSwitch"/> is in the "Off" state.
    /// </summary>
    [Bindable(true)]
    public object? OffContent
    {
        get => GetValue(OffContentProperty);
        set => SetValue(OffContentProperty, value);
    }

    /// <summary>
    /// Gets or sets the content that should be displayed when the <see cref="ToggleSwitch"/> is in the "On" state.
    /// </summary>
    [Bindable(true)]
    public object? OnContent
    {
        get => GetValue(OnContentProperty);
        set => SetValue(OnContentProperty, value);
    }

    /// <summary>
    /// Gets or sets the position of the label content relative to the toggle switch.
    /// </summary>
    [System.ComponentModel.Bindable(true)]
    [System.ComponentModel.Category("Layout")]
    public ElementPlacement LabelPosition
    {
        get => (ElementPlacement)GetValue(LabelPositionProperty);
        set => SetValue(LabelPositionProperty, value);
    }

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        UpdateTrack(false);
    }

    private static void OnIsCheckedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var toggle = (ToggleSwitch)sender;
        toggle.UpdateTrack(
            toggle.IsLoaded && toggle.IsVisible && toggle.IsEnabled && Motion.GetIsEnabled(toggle)
        );
    }

    private static void OnIsEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.NewValue is false)
        {
            ((ToggleSwitch)sender).UpdateTrack(false);
        }
    }

    private static void OnUnloaded(object sender, RoutedEventArgs args) =>
        ((ToggleSwitch)sender).UpdateTrack(false);

    private void UpdateTrack(bool animate)
    {
        if (GetTemplateChild("PART_AnimatedSwitch") is not System.Windows.Controls.Grid)
        {
            return;
        }

        bool on = IsChecked is true;
        UpdateLayer("ToggleRectangle", !on);
        UpdateLayer("ActiveToggleRectangle", on);
        UpdateLayer("ToggleEllipse", !on);
        UpdateLayer("ActiveToggleEllipse", on);

        void UpdateLayer(string name, bool visible)
        {
            if (GetTemplateChild(name) is not Rectangle layer)
            {
                return;
            }

            double opacity = visible ? 1 : 0;
            Slide(layer, OpacityProperty, layer.Opacity, opacity);

            if (layer.RenderTransform is not TranslateTransform position)
            {
                return;
            }

            double target = on ? 9 : -9;
            if (position.X == target && !position.HasAnimatedProperties)
            {
                return;
            }

            if (position.IsFrozen)
            {
                layer.RenderTransform = position = position.Clone();
            }

            Slide(position, TranslateTransform.XProperty, position.X, target);
        }

        void Slide<T>(T layer, DependencyProperty property, double from, double to)
            where T : DependencyObject, IAnimatable
        {
            if (animate && from != to)
            {
                var slide = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(167))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                };
                slide.Freeze();
                layer.BeginAnimation(property, slide);
                return;
            }

            if (layer.HasAnimatedProperties)
            {
                layer.BeginAnimation(property, null);
            }
            else if (from == to)
            {
                return;
            }

            layer.SetValue(property, to);
        }
    }
}
