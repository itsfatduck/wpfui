// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using UiButton = Wpf.Ui.Controls.Button;

namespace Wpf.Ui.UnitTests.Controls;

public class ButtonTests
{
    [Fact]
    public Task PressedForegroundBinding_FollowsTheButtonWhenItsItemChanges() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var factory = new FrameworkElementFactory(typeof(UiButton));
            factory.SetBinding(UiButton.PressedForegroundProperty, new Binding());
            var host = new ContentPresenter
            {
                Content = Brushes.Crimson,
                ContentTemplate = new DataTemplate { VisualTree = factory },
            };
            window.Content = host;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            UiButton button = Assert.IsType<UiButton>(VisualTreeHelper.GetChild(host, 0));
            Assert.Same(host, button.TemplatedParent);
            MultiTrigger pressed = Assert.Single(
                button.Template.Triggers.OfType<MultiTrigger>(),
                trigger => trigger.Conditions.Any(c => c.Property == UiButton.IsPressedProperty && c.Value is true)
            );
            Setter foreground = Assert.Single(
                pressed.Setters.OfType<Setter>(),
                setter => setter.Property == UiButton.ForegroundProperty && string.IsNullOrEmpty(setter.TargetName)
            );

            // Exercise the template binding without moving the desktop pointer.
            button.SetBinding(UiButton.ForegroundProperty, Assert.IsType<Binding>(foreground.Value));
            await Dispatcher.Yield(DispatcherPriority.DataBind);
            Assert.Same(Brushes.Crimson, button.Foreground);

            host.Content = Brushes.RoyalBlue;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Same(button, VisualTreeHelper.GetChild(host, 0));
            Assert.Same(Brushes.RoyalBlue, button.Foreground);
        });
}
