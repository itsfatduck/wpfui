// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Wpf.Ui.Controls;

internal sealed class NavigationViewPane : Grid
{
    public static readonly DependencyProperty PaneWidthProperty = DependencyProperty.Register(
        nameof(PaneWidth),
        typeof(double),
        typeof(NavigationViewPane),
        new PropertyMetadata(double.NaN, OnPaneWidthChanged)
    );

    static NavigationViewPane()
    {
        Motion.IsEnabledProperty.OverrideMetadata(
            typeof(NavigationViewPane),
            new FrameworkPropertyMetadata(OnIsEnabledChanged)
        );
    }

    public NavigationViewPane() => Unloaded += (_, _) => StopTransition();

    public double PaneWidth
    {
        get => (double)GetValue(PaneWidthProperty);
        set => SetValue(PaneWidthProperty, value);
    }

    private static void OnPaneWidthChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var pane = (NavigationViewPane)d;
        double start = pane.Width;
        double end = pane.PaneWidth;
        pane.Width = end;
        if (
            pane.IsLoaded
            && Motion.GetIsEnabled(pane)
            && double.IsFinite(start)
            && double.IsFinite(end)
            && start != end
        )
        {
            Motion.Animate(
                pane,
                new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(160)) { AccelerationRatio = 0.4 },
                WidthProperty
            );
        }
        else
        {
            pane.StopTransition();
        }
    }

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false)
        {
            ((NavigationViewPane)d).StopTransition();
        }
    }

    private void StopTransition() => BeginAnimation(WidthProperty, null);
}
