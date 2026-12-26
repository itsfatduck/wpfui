// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Shapes;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

// ReSharper disable CheckNamespace
namespace Wpf.Ui.Controls;

/// <summary>
/// Control that draws a symmetrical arc with rounded edges.
/// </summary>
/// <example>
/// <code lang="xml">
/// &lt;ui:Arc
///     EndAngle="359"
///     StartAngle="0"
///     Stroke="{ui:ThemeResource SystemAccentColorSecondaryBrush}"
///     StrokeThickness="2"
///     Visibility="Visible" /&gt;
/// </code>
/// </example>
public class Arc : Shape
{
    /// <summary>Identifies the <see cref="StartAngle"/> dependency property.</summary>
    public static readonly DependencyProperty StartAngleProperty = DependencyProperty.Register(
        nameof(StartAngle),
        typeof(double),
        typeof(Arc),
        new PropertyMetadata(0.0d, PropertyChangedCallback)
    );

    /// <summary>Identifies the <see cref="EndAngle"/> dependency property.</summary>
    public static readonly DependencyProperty EndAngleProperty = DependencyProperty.Register(
        nameof(EndAngle),
        typeof(double),
        typeof(Arc),
        new PropertyMetadata(0.0d, PropertyChangedCallback)
    );

    /// <summary>Identifies the <see cref="SweepDirection"/> dependency property.</summary>
    public static readonly DependencyProperty SweepDirectionProperty = DependencyProperty.Register(
        nameof(SweepDirection),
        typeof(SweepDirection),
        typeof(Arc),
        new PropertyMetadata(SweepDirection.Clockwise, PropertyChangedCallback)
    );

    static Arc()
    {
        // Modify the metadata of the StrokeStartLineCap dependency property.
        StrokeStartLineCapProperty.OverrideMetadata(
            typeof(Arc),
            new FrameworkPropertyMetadata(PenLineCap.Round, PropertyChangedCallback)
        );

        // Modify the metadata of the StrokeEndLineCap dependency property.
        StrokeEndLineCapProperty.OverrideMetadata(
            typeof(Arc),
            new FrameworkPropertyMetadata(PenLineCap.Round, PropertyChangedCallback)
        );
    }

    /// <summary>
    /// Gets or sets the initial angle from which the arc will be drawn.
    /// </summary>
    public double StartAngle
    {
        get => (double)GetValue(StartAngleProperty);
        set => SetValue(StartAngleProperty, value);
    }

    /// <summary>
    /// Gets or sets the final angle from which the arc will be drawn.
    /// </summary>
    public double EndAngle
    {
        get => (double)GetValue(EndAngleProperty);
        set => SetValue(EndAngleProperty, value);
    }

    /// <summary>
    /// Gets or sets the direction to where the arc will be drawn.
    /// </summary>
    public SweepDirection SweepDirection
    {
        get => (SweepDirection)GetValue(SweepDirectionProperty);
        set => SetValue(SweepDirectionProperty, value);
    }

    /// <summary>
    /// Gets a value indicating whether one of the two larger arc sweeps is chosen; otherwise, if is <see langword="false"/>, one of the smaller arc sweeps is chosen.
    /// </summary>
    public bool IsLargeArc { get; internal set; } = false;

    /// <inheritdoc />
    protected override Geometry DefiningGeometry => DefinedGeometry();

    /// <summary>Builds the arc in the control's coordinates, including the stroke inset.</summary>
    protected Geometry DefinedGeometry()
    {
        double inset = StrokeThickness / 2;
        var radii = new Size(
            Math.Max(0, (RenderSize.Width / 2) - inset),
            Math.Max(0, (RenderSize.Height / 2) - inset)
        );
        double first = Math.Min(StartAngle, EndAngle);
        double last = Math.Max(StartAngle, EndAngle);
        var path = new StreamGeometry { Transform = new TranslateTransform(inset, inset) };
        using StreamGeometryContext drawing = path.Open();
        drawing.BeginFigure(PointAtAngle(first), isFilled: false, isClosed: false);
        drawing.ArcTo(
            PointAtAngle(last),
            radii,
            rotationAngle: 0,
            IsLargeArc,
            SweepDirection,
            isStroked: true,
            isSmoothJoin: false
        );

        return path;
    }

    /// <summary>Gets a point relative to the inset ellipse, with zero degrees at the top.</summary>
    protected Point PointAtAngle(double angle)
    {
        double degrees = angle % 360;
        double radians = (degrees < 0 ? degrees + 360 : degrees) * (Math.PI / 180);
        double horizontal = Math.Sin(radians);
        if (SweepDirection == SweepDirection.Counterclockwise)
        {
            horizontal = -horizontal;
        }

        double radiusX = (RenderSize.Width - StrokeThickness) / 2;
        double radiusY = (RenderSize.Height - StrokeThickness) / 2;
        return new Point(radiusX * (1 + horizontal), radiusY * (1 - Math.Cos(radians)));
    }

    /// <summary>
    /// Event triggered when one of the key parameters is changed. Forces the geometry to be redrawn.
    /// </summary>
    protected static void PropertyChangedCallback(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Arc control)
        {
            return;
        }

        control.IsLargeArc = Math.Abs(control.EndAngle - control.StartAngle) > 180;
        control.InvalidateVisual();
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // Geometry calculations depend on RenderSize, so we need to invalidate visual when size changes.
        // The base Shape class doesn't do this automatically for custom-sized geometries.
        InvalidateVisual();

        return base.ArrangeOverride(finalSize);
    }
}
