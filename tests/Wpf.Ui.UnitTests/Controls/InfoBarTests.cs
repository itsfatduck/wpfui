// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using InfoBar = Wpf.Ui.Controls.InfoBar;
using SymbolIcon = Wpf.Ui.Controls.SymbolIcon;
using UiButton = Wpf.Ui.Controls.Button;

namespace Wpf.Ui.UnitTests.Controls;

public class InfoBarTests
{
    [Theory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public Task CloseButton_LeavesRoomForWrappedTextAndReleasesItsColumn(FlowDirection direction) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Height = 460;
            var bar = new InfoBar
            {
                Width = 250,
                FontSize = 20,
                FlowDirection = direction,
                Title = "Note",
                Message = "A long message that must wrap on a narrow surface.",
                IsOpen = true,
            };
            window.Content = bar;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var close = (UiButton)bar.Template.FindName("CloseButton", bar);
            var message = (TextBlock)bar.Template.FindName("MessageText", bar);
            var title = (TextBlock)bar.Template.FindName("TitleText", bar);
            Rect Bounds(FrameworkElement element) =>
                element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize));

            Assert.True(close.ActualWidth >= 37 && close.ActualHeight >= 37);
            Assert.True(close.Focusable && close.IsTabStop);
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(close)));
            Assert.Equal(AutomationProperties.GetName(close), Assert.IsType<string>(close.ToolTip));
            Assert.True(message.ActualHeight > title.ActualHeight);
            Assert.True(Bounds(message).Top >= Bounds(title).Bottom - 1);
            Assert.True(
                direction == FlowDirection.LeftToRight
                    ? Bounds(message).Right < Bounds(close).Left
                    : Bounds(message).Left > Bounds(close).Right
            );

            FrameworkElement textPanel = Assert.IsAssignableFrom<FrameworkElement>(
                VisualTreeHelper.GetParent(message)
            );
            double width = textPanel.ActualWidth;
            double closeSpace = close.ActualWidth + close.Margin.Left + close.Margin.Right;
            bar.IsClosable = false;
            bar.Title = string.Empty;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.False(close.IsVisible);
            Assert.False(title.IsVisible);
            Assert.InRange(textPanel.ActualWidth - width, closeSpace - 1, closeSpace + 1);
            Assert.True(Bounds(message).Bottom <= Bounds(bar).Bottom);

            bar.IsClosable = true;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(close.IsVisible);
            Assert.Same(bar.TemplateButtonCommand, close.Command);
            bar.TemplateButtonCommand.Execute(null);
            Assert.False(bar.IsOpen);
        });

    [Fact]
    public Task InformationalIcon_FollowsTheThemeBrushWhenContrastChanges() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var bar = new InfoBar { IsOpen = true, Message = "Ready" };
            window.Content = bar;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var icon = (SymbolIcon)bar.Template.FindName("SymbolIcon", bar);

            window.Resources.MergedDictionaries[0] = new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/Wpf.Ui;component/Resources/Theme/HCWhite.xaml"),
            };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Color highlight = Assert
                .IsType<SolidColorBrush>(window.FindResource("SystemColorHighlightColorBrush"))
                .Color;
            Assert.Equal(highlight, Assert.IsType<SolidColorBrush>(icon.Foreground).Color);
        });
}
