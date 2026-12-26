// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Media;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class ArcTests
{
    [Fact]
    public Task SubclassesCanTransformTheArcAndAccessPointsInsideAnOversizedStroke() =>
        ControlTestWindow.RunAsync(_ =>
        {
            var arc = new TestArc { EndAngle = 90, StrokeThickness = 12 };
            arc.Measure(new Size(10, 20));
            arc.Arrange(new Rect(0, 0, 10, 20));

            Assert.Equal(-2, arc.Position(90).X, 5);
            Assert.Equal(4, arc.Position(90).Y, 5);
            Geometry path = arc.Geometry;
            Assert.Equal(6, path.Transform.Value.OffsetX);
            Assert.Equal(6, path.Transform.Value.OffsetY);
            path.Transform = Transform.Identity;
            Assert.False(path.IsFrozen);
            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(SweepDirection.Clockwise, 50, 96)]
    [InlineData(SweepDirection.Counterclockwise, 2, 0)]
    public Task QuarterTurnStartsAtTheTopAndKeepsTheStrokeInside(
        SweepDirection direction,
        double left,
        double pointX
    ) =>
        ControlTestWindow.RunAsync(_ =>
        {
            var arc = new TestArc { EndAngle = 90, StrokeThickness = 4, SweepDirection = direction };
            arc.Measure(new Size(100, 60));
            arc.Arrange(new Rect(0, 0, 100, 60));

            Rect bounds = arc.Geometry.Bounds;
            Assert.Equal(left, bounds.Left, 5);
            Assert.Equal(2, bounds.Top, 5);
            Assert.Equal(48, bounds.Width, 5);
            Assert.Equal(28, bounds.Height, 5);
            Assert.Equal(pointX, arc.Position(450).X, 5);
            Assert.Equal(28, arc.Position(-270).Y, 5);
            Assert.Equal(arc.Position(90), arc.Position(-270));

            arc.StartAngle = 270;
            arc.EndAngle = 0;
            Assert.True(arc.IsLargeArc);
            Assert.Equal(96, arc.Geometry.Bounds.Width, tolerance: 0.01);
            Assert.Equal(56, arc.Geometry.Bounds.Height, tolerance: 0.01);

            arc.Arrange(new Rect(0, 0, 64, 64));
            Assert.Equal(60, arc.Geometry.Bounds.Height, tolerance: 0.01);
            return Task.CompletedTask;
        });

    private sealed class TestArc : Arc
    {
        public Geometry Geometry => DefinedGeometry();

        public Point Position(double angle) => PointAtAngle(angle);
    }
}
