// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Reflection;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace Wpf.Ui.UnitTests.Controls;

public class RatingControlTests
{
    [Fact]
    public Task ChangingMaximum_CoercesTheEffectiveValueAndRefreshesTheScale() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var rating = new RatingControl { MaxRating = 3 };
            window.Content = rating;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var changes = new List<double>();
            rating.ValueChanged += (_, _) => changes.Add(rating.Value);

            rating.Value = 4;
            Assert.Equal(3, rating.Value);
            Assert.True(Star(rating, 5).Filled);
            rating.Value = 5;
            rating.MaxRating = 2;
            Assert.Equal(2, rating.Value);
            Assert.Equal(new[] { 3D, 2D }, changes);

            rating.Value = 1;
            Assert.True(Star(rating, 2).Filled);
            Assert.Equal(SymbolRegular.StarHalf28, Star(rating, 3).Symbol);
            rating.MaxRating = 10;
            Assert.Equal(1, rating.Value);
            Assert.Equal(SymbolRegular.StarHalf28, Star(rating, 1).Symbol);
            Assert.False(Star(rating, 2).Filled);

            rating.MaxRating = 0;
            Assert.Equal(0, rating.Value);
            Assert.False(Star(rating, 1).Filled);
            Assert.Equal(SymbolRegular.Star28, Star(rating, 1).Symbol);
        });

    [Theory]
    [InlineData(true, 2.5)]
    [InlineData(false, 2)]
    public Task KeyboardAndPointer_KeepTheBindingAndRespectTheMaximum(bool halfStars, double previous) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var source = new System.Windows.Controls.Slider { Value = previous };
            var rating = new RatingControl { MaxRating = 3, HalfStarEnabled = halfStars };
            BindingExpressionBase binding = rating.SetBinding(
                RatingControl.ValueProperty,
                new Binding(nameof(source.Value)) { Source = source, Mode = BindingMode.TwoWay }
            );
            window.Content = rating;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            ReleaseKey(rating, Key.Right);
            ReleaseKey(rating, Key.Right);
            Assert.Equal(3, rating.Value);
            Assert.Equal(3, source.Value);
            ReleaseKey(rating, Key.Down);
            Assert.Equal(previous, rating.Value);
            Assert.Equal(previous, source.Value);

            Point end = PointInPart(rating, "StarsContainer", 0.99);
            Pointer(rating, "UpdateStarsOnMousePreview", end);
            Assert.Equal(previous, rating.Value);
            Assert.True(Star(rating, 5).Filled);
            Pointer(rating, "UpdateStarsOnMouseClick", end);
            Assert.Equal(3, rating.Value);
            Assert.Equal(3, source.Value);
            Assert.Same(binding, rating.GetBindingExpression(RatingControl.ValueProperty));
        });

    [Theory]
    [InlineData(5, true, 50, 2.5)]
    [InlineData(5, false, 50, 3)]
    [InlineData(3, true, 50, 1.5)]
    [InlineData(3, false, 50, 2)]
    [InlineData(10, true, 50, 5)]
    [InlineData(10, false, 100, 10)]
    [InlineData(0, true, 100, 0)]
    public Task Pointer_UsesTheConfiguredSteps(int maximum, bool halfStars, double offset, double value) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var rating = new RatingControl { MaxRating = maximum, HalfStarEnabled = halfStars };
            window.Content = rating;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Pointer(rating, "UpdateStarsOnMouseClick", PointInPart(rating, "StarsContainer", offset / 100));
            Assert.Equal(value, rating.Value);
        });

    [Fact]
    public Task ContentBesideStars_DoesNotPreviewOrSetTheMaximum() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var rating = new RatingControl { Content = "Rating", MaxRating = 3, Value = 1.5 };
            window.Content = rating;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Point end = PointInPart(rating, "StarsContainer", 0.99);
            Point label = PointInPart(rating, "ContentGrid", 0.5);
            Assert.True(label.X > end.X);
            Pointer(rating, "UpdateStarsOnMousePreview", end);
            Assert.True(Star(rating, 5).Filled);
            Pointer(rating, "UpdateStarsOnMousePreview", label);
            Assert.False(Star(rating, 5).Filled);
            Assert.Equal(SymbolRegular.StarHalf28, Star(rating, 3).Symbol);
            Pointer(rating, "UpdateStarsOnMouseClick", label);
            Assert.Equal(1.5, rating.Value);
            Pointer(rating, "UpdateStarsOnMouseClick", end);
            Assert.Equal(3, rating.Value);
        });

    [Theory]
    [InlineData(true, 9.5)]
    [InlineData(false, 9)]
    public Task TenPointScale_ReservesFiveFilledStarsForTheMaximum(bool halfStars, double previous) =>
        ControlTestWindow.RunAsync(async window =>
        {
            var rating = new RatingControl { MaxRating = 10, HalfStarEnabled = halfStars, Value = previous };
            window.Content = rating;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.True(Star(rating, 4).Filled);
            Assert.False(Star(rating, 5).Filled);
            Assert.Equal(SymbolRegular.StarHalf28, Star(rating, 5).Symbol);
            ReleaseKey(rating, Key.Right);
            Assert.Equal(10, rating.Value);
            Assert.True(Star(rating, 5).Filled);
        });

    [Fact]
    public Task DefaultScale_PreservesWholeAndHalfStarPresentation() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var rating = new RatingControl { Value = 2.5 };
            window.Content = rating;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(SymbolRegular.StarHalf28, Star(rating, 3).Symbol);

            rating.HalfStarEnabled = false;
            Assert.True(Star(rating, 3).Filled);
            Assert.False(Star(rating, 4).Filled);
            Assert.Equal(2.5, rating.Value);
        });

    private static Point PointInPart(RatingControl rating, string name, double fraction)
    {
        FrameworkElement part = Assert.IsAssignableFrom<FrameworkElement>(rating.Template.FindName(name, rating));
        Assert.True(part.ActualWidth > 0 && part.ActualHeight > 0);
        return part.TranslatePoint(new Point(part.ActualWidth * fraction, part.ActualHeight / 2), rating);
    }

    private static SymbolIcon Star(RatingControl rating, int number) =>
        Assert.IsType<SymbolIcon>(rating.Template.FindName($"PART_Star{number}", rating));

    private static void ReleaseKey(RatingControl rating, Key key)
    {
        var args = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(rating),
            Environment.TickCount,
            key
        )
        {
            RoutedEvent = Keyboard.KeyUpEvent,
        };
        rating.RaiseEvent(args);
    }

    private static void Pointer(RatingControl rating, string method, Point position) =>
        typeof(RatingControl)
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(rating, [position]);
}
