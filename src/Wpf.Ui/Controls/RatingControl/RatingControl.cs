// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Input;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

/// <summary>
/// Displays the rating scale with interactions.
/// </summary>
[TemplatePart(Name = "PART_Star1", Type = typeof(SymbolIcon))]
[TemplatePart(Name = "PART_Star2", Type = typeof(SymbolIcon))]
[TemplatePart(Name = "PART_Star3", Type = typeof(SymbolIcon))]
[TemplatePart(Name = "PART_Star4", Type = typeof(SymbolIcon))]
[TemplatePart(Name = "PART_Star5", Type = typeof(SymbolIcon))]
public class RatingControl : System.Windows.Controls.ContentControl
{
    private const int StarCount = 5;
    private readonly SymbolIcon?[] _stars = new SymbolIcon?[StarCount];
    private FrameworkElement? _starsContainer;

    /// <summary>Identifies the <see cref="Value"/> dependency property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(double),
        typeof(RatingControl),
        new PropertyMetadata(0.0D, OnValueChanged, CoerceValue)
    );

    /// <summary>Identifies the <see cref="MaxRating"/> dependency property.</summary>
    public static readonly DependencyProperty MaxRatingProperty = DependencyProperty.Register(
        nameof(MaxRating),
        typeof(int),
        typeof(RatingControl),
        new PropertyMetadata(StarCount, OnScaleChanged, (_, value) => Math.Max(0, (int)value))
    );

    /// <summary>Identifies the <see cref="HalfStarEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty HalfStarEnabledProperty = DependencyProperty.Register(
        nameof(HalfStarEnabled),
        typeof(bool),
        typeof(RatingControl),
        new PropertyMetadata(true, OnScaleChanged)
    );

    /// <summary>Identifies the <see cref="ValueChanged"/> routed event.</summary>
    public static readonly RoutedEvent ValueChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(ValueChanged),
        RoutingStrategy.Bubble,
        typeof(RoutedEventHandler),
        typeof(RatingControl)
    );

    /// <summary>
    /// Gets or sets the rating value.
    /// </summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>
    /// Gets or sets the maximum rating. The five stars show the proportion of this maximum.
    /// </summary>
    public int MaxRating
    {
        get => (int)GetValue(MaxRatingProperty);
        set => SetValue(MaxRatingProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether half of the star can be selected.
    /// </summary>
    public bool HalfStarEnabled
    {
        get => (bool)GetValue(HalfStarEnabledProperty);
        set => SetValue(HalfStarEnabledProperty, value);
    }

    /// <summary>
    /// Occurs after the user selects the rating.
    /// </summary>
    public event RoutedEventHandler ValueChanged
    {
        add => AddHandler(ValueChangedEvent, value);
        remove => RemoveHandler(ValueChangedEvent, value);
    }

    /// <summary>
    /// Is called when <see cref="Value"/> changes.
    /// </summary>
    protected virtual void OnValueChanged(double oldValue)
    {
        if (!Value.Equals(oldValue))
        {
            RaiseEvent(new RoutedEventArgs(ValueChangedEvent));
        }

        UpdateStars(Value);
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        UpdateStars(Value);
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            UpdateStarsOnMousePreview(e.GetPosition(this));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.LeftButton == MouseButtonState.Pressed)
        {
            UpdateStarsOnMouseClick(e.GetPosition(this));
        }
    }

    /// <inheritdoc />
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);

        double step = HalfStarEnabled ? 0.5D : 1D;
        if (e.Key is Key.Right or Key.Up && Value < MaxRating)
        {
            SetCurrentValue(ValueProperty, Math.Min(MaxRating, Value + step));
        }
        else if (e.Key is Key.Left or Key.Down && Value > 0)
        {
            SetCurrentValue(ValueProperty, Math.Max(0, Value - step));
        }
    }

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        for (int i = 0; i < _stars.Length; i++)
        {
            _stars[i] = GetTemplateChild($"PART_Star{i + 1}") as SymbolIcon;
        }

        var panel = _stars[0]?.Parent as System.Windows.Controls.Panel;
        _starsContainer = panel?.Children.Count == StarCount && _stars[^1]?.Parent == panel ? panel : null;
        UpdateStars(Value);
    }

    private void UpdateStarsOnMousePreview(Point position)
    {
        UpdateStars(RatingAt(position) ?? Value);
    }

    private void UpdateStarsOnMouseClick(Point position)
    {
        if (RatingAt(position) is double value)
        {
            SetCurrentValue(ValueProperty, value);
        }
    }

    private double? RatingAt(Point position)
    {
        FrameworkElement stars = _starsContainer ?? this;
        Point local = TranslatePoint(position, stars);
        var bounds = new Rect(stars.RenderSize);
        if (bounds.Width <= 0 || bounds.Height <= 0 || !bounds.Contains(local))
        {
            return null;
        }

        return SnapRating(local.X * MaxRating / bounds.Width);
    }

    private double SnapRating(double rating)
    {
        // The original five-star control advances two percentage points into each half star.
        double halfSteps = Math.Floor((rating * 2) + 0.8D);
        if (HalfStarEnabled)
        {
            return halfSteps / 2;
        }

        return halfSteps < 2 ? 0 : Math.Ceiling(halfSteps / 2);
    }

    private double FilledStars(double rating)
    {
        if (MaxRating == StarCount)
        {
            return SnapRating(rating);
        }

        if (rating <= 0)
        {
            return 0;
        }

        if (rating >= MaxRating)
        {
            return StarCount;
        }

        double halves = Math.Round(rating * StarCount * 2 / MaxRating, MidpointRounding.AwayFromZero);
        return Math.Min(StarCount - 0.5D, halves / 2);
    }

    private void UpdateStars(double rating)
    {
        double filled = FilledStars(rating);
        for (int i = 0; i < _stars.Length; i++)
        {
            if (_stars[i] is not { } star)
            {
                continue;
            }

            star.Filled = filled >= i + 1;
            star.Symbol = filled == i + 0.5D ? SymbolRegular.StarHalf28 : SymbolRegular.Star28;
        }
    }

    private static object CoerceValue(DependencyObject d, object? baseValue) =>
        baseValue is double value && !double.IsNaN(value)
            ? Math.Clamp(value, 0D, ((RatingControl)d).MaxRating)
            : 0D;

    private static void OnScaleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (RatingControl)d;
        if (e.Property == MaxRatingProperty)
        {
            control.CoerceValue(ValueProperty);
        }

        control.UpdateStars(control.Value);
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((RatingControl)d).OnValueChanged((double)e.OldValue);
    }
}
