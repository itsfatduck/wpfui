// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Motion = Wpf.Ui.Controls.Motion;
using SymbolIcon = Wpf.Ui.Controls.SymbolIcon;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;

namespace Wpf.Ui.UnitTests.Controls;

public class MenuSurfaceTests
{
    [Fact]
    public Task LoadingControlsPreservesTheWindowsMenuAlignment() =>
        ControlTestWindow.RunAsync(_ =>
        {
            // The metric and the system parameter have separate caches in WPF.
            Assert.Equal(SystemParameters.IsMenuDropRightAligned, SystemParameters.MenuDropAlignment);
            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task TopLevelSubmenuOffsetsItsShadowAtThePreferredEdge(bool useUiItem) =>
        ControlTestWindow.RunAsync(async window =>
        {
            MenuItem item = useUiItem ? new Wpf.Ui.Controls.MenuItem() : new MenuItem();
            item.Header = "File";
            item.Items.Add(new MenuItem { Header = "Open recent document" });
            window.Content = new Menu { Items = { item } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Popup popup = Assert.IsType<Popup>(item.Template.FindName("Popup", item));
            Assert.Equal(SystemParameters.MenuDropAlignment ? 12 : -12, popup.HorizontalOffset);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SubmenuChevronFollowsTheKeyThatOpensIt(bool useUiItem) =>
        ControlTestWindow.RunAsync(async window =>
        {
            MenuItem item = useUiItem ? new Wpf.Ui.Controls.MenuItem() : new MenuItem();
            item.Header = "Recent";
            item.Items.Add(new MenuItem { Header = "Document" });
            window.Content = item;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(MenuItemRole.SubmenuHeader, item.Role);
            SymbolIcon arrow = Assert.IsType<SymbolIcon>(
                item.Template.FindName("Chevron", item)
            );
            Assert.Equal(SymbolRegular.ChevronRight20, arrow.Symbol);
            window.FlowDirection = FlowDirection.RightToLeft;
            Assert.Equal(SymbolRegular.ChevronLeft20, arrow.Symbol);
            window.FlowDirection = FlowDirection.LeftToRight;
            Assert.Equal(SymbolRegular.ChevronRight20, arrow.Symbol);
        });

    [Fact]
    public Task EditorMenuUsesTheLoadedContextMenuStyleBeforeReturningToTheDispatcher() =>
        ControlTestWindow.RunAsync(_ =>
        {
            var styles = new Wpf.Ui.Markup.ControlsDictionary();
            Type? editor = typeof(ContextMenu).Assembly.GetType(
                "System.Windows.Documents.TextEditorContextMenu+EditorContextMenu"
            );
            Assert.NotNull(editor);
            Style menu = Assert.IsType<Style>(styles["UiContextMenu"]);
            Style editorStyle = Assert.IsType<Style>(styles[editor]);
            Assert.Same(menu, editorStyle.BasedOn);
            Assert.Same(menu, Assert.IsType<Style>(styles[typeof(ContextMenu)]).BasedOn);
            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ContextMenu_SettlesWhenMotionIsOffAndDoesNotReplay(bool nested) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Resources.MergedDictionaries.Insert(
                0,
                new ResourceDictionary { [SystemParameters.MenuPopupAnimationKey] = PopupAnimation.Fade }
            );
            var anchor = new Button();
            var item = new MenuItem { Header = "More" };
            item.Items.Add(new MenuItem { Header = "Open" });
            var menu = new ContextMenu { PlacementTarget = anchor };
            menu.Items.Add(item);
            menu.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ThemesDictionary());
            menu.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ControlsDictionary());
            window.Content = anchor;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Motion.SetIsEnabled(window, false);

            try
            {
                menu.IsOpen = true;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Popup popup = Assert.IsType<Popup>(LogicalTreeHelper.GetParent(menu));
                Assert.Equal(PopupAnimation.None, popup.PopupAnimation);
                if (nested)
                {
                    item.IsSubmenuOpen = true;
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                }

                Control owner = nested ? item : menu;
                string name = nested ? "SubmenuBorder" : "Border";
                var surface = (Border)owner.Template.FindName(name, owner);
                Assert.True(surface.IsVisible);
                Assert.False(Motion.GetIsEnabled(surface));
                Assert.False(surface.RenderTransform.HasAnimatedProperties);
                Assert.Equal(0, surface.RenderTransform.Value.OffsetY);
                Motion.SetIsEnabled(window, true);
                Assert.True(Motion.GetIsEnabled(surface));
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.Equal(0, surface.RenderTransform.Value.OffsetY);
                Assert.False(surface.RenderTransform.HasAnimatedProperties);
            }
            finally
            {
                menu.IsOpen = false;
            }
        });

    [Theory]
    [InlineData("HC1")]
    [InlineData("HC2")]
    [InlineData("HCWhite")]
    [InlineData("HCBlack")]
    public Task Highlight_UsesAReadableThemePair(string palette) =>
        ControlTestWindow.RunAsync(async window =>
        {
            window.Resources.MergedDictionaries.Add(
                new ResourceDictionary
                {
                    Source = new Uri(
                        $"pack://application:,,,/Wpf.Ui;component/Resources/Theme/{palette}.xaml"
                    ),
                }
            );
            var item = new TestMenuItem
            {
                Header = "Select",
                Style = (Style)window.FindResource(typeof(MenuItem)),
            };
            window.Content = new Menu { Items = { item } };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            item.Highlight();
            var surface = (Border)item.Template.FindName("Border", item);
            var header = (ContentPresenter)item.Template.FindName("Header", item);
            var ink = (SolidColorBrush)System.Windows.Documents.TextElement.GetForeground(header);
            Assert.Equal(
                window.FindResource("SystemColorHighlightColor"),
                ((SolidColorBrush)surface.Background).Color
            );
            Assert.Equal(window.FindResource("SystemColorHighlightTextColor"), ink.Color);

            item.IsEnabled = false;
            Assert.Same(window.FindResource("TextFillColorDisabledBrush"), item.Foreground);
        });

    private sealed class TestMenuItem : MenuItem
    {
        public void Highlight() => IsHighlighted = true;
    }
}
