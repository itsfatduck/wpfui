// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using Button = System.Windows.Controls.Button;

namespace Wpf.Ui.UnitTests.Controls;

public class BreadcrumbBarTests
{
    [Fact]
    public Task Load_CollapsedTrailWaitsForContainersBeforeMarkingTheLastItem() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var bar = new BreadcrumbBar
            {
                ItemsSource = new[] { "Root", "Current" },
                Visibility = Visibility.Collapsed,
            };
            Exception? loadError = null;
            void CaptureLoadError(object sender, DispatcherUnhandledExceptionEventArgs args)
            {
                loadError ??= args.Exception;
                args.Handled = true;
            }

            window.Dispatcher.UnhandledException += CaptureLoadError;
            try
            {
                window.Content = bar;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }
            finally
            {
                window.Dispatcher.UnhandledException -= CaptureLoadError;
            }

            Assert.Null(loadError);
            Assert.True(bar.IsLoaded);
            Assert.Null(bar.ItemContainerGenerator.ContainerFromIndex(1));

            bar.Visibility = Visibility.Visible;
            await AssertTrailAsync(bar, "Root", "Current");
        });

    [Fact]
    public Task CollectionChanges_DisableOnlyTheCurrentLastButton() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var items = new ObservableCollection<string>();
            var bar = new BreadcrumbBar { ItemsSource = items };
            window.Content = bar;
            await AssertTrailAsync(bar);

            items.Add("Root");
            await AssertTrailAsync(bar, "Root");
            items.Add("Folder");
            await AssertTrailAsync(bar, "Root", "Folder");
            items[1] = "Other";
            await AssertTrailAsync(bar, "Root", "Other");
            items.RemoveAt(1);
            await AssertTrailAsync(bar, "Root");
            items.Clear();
            await AssertTrailAsync(bar);

            items.Add("Root");
            items.Add("Folder");
            items.Add("Current");
            await AssertTrailAsync(bar, "Root", "Folder", "Current");
            items.Move(2, 0);
            await AssertTrailAsync(bar, "Current", "Root", "Folder");
            items.Move(0, 2);
            await AssertTrailAsync(bar, "Root", "Folder", "Current");
        });

    [Fact]
    public Task Reload_TracksChangesWhileDetachedAndRaisesOneClickAfterRepeatedLoads() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var items = new ObservableCollection<string> { "Root", "Current" };
            var bar = new BreadcrumbBar { ItemsSource = items };
            var clicks = new List<BreadcrumbBarItemClickedEventArgs>();
            bar.ItemClicked += (_, args) => clicks.Add(args);
            window.Content = bar;
            await AssertTrailAsync(bar, "Root", "Current");

            foreach (string folder in new[] { "First", "Second" })
            {
                window.Content = null;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.False(bar.IsLoaded);
                items[1] = folder;
                window.Content = bar;
                await AssertTrailAsync(bar, "Root", folder);
                items.Add("Current");
                await AssertTrailAsync(bar, "Root", folder, "Current");
                items.RemoveAt(2);
                await AssertTrailAsync(bar, "Root", folder);
            }

            InvokeButton(bar, 0).Invoke();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(0, Assert.Single(clicks).Index);
        });

    [Fact]
    public Task Click_EqualItemsUseTheClickedPositionAndInstance() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var first = new Segment("Folder");
            var second = new Segment("Folder");
            var last = new Segment("Folder");
            var bar = new BreadcrumbBar { ItemsSource = new[] { first, second, last } };
            var clicks = new List<BreadcrumbBarItemClickedEventArgs>();
            bar.ItemClicked += (_, args) => clicks.Add(args);
            window.Content = bar;
            await AssertTrailAsync(bar, first, second, last);

            Assert.Throws<ElementNotEnabledException>(InvokeButton(bar, 2).Invoke);
            InvokeButton(bar, 1).Invoke();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            BreadcrumbBarItemClickedEventArgs click = Assert.Single(clicks);
            Assert.Equal(1, click.Index);
            Assert.Same(second, click.Item);
        });

    [Fact]
    public Task Click_PreservesRawCommandParametersAndExplicitContainerContent() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var root = new Segment("Root");
            var folder = new Segment("Folder");
            var bar = new BreadcrumbBar
            {
                Items = { root, new BreadcrumbBarItem { Content = folder }, "Current" },
            };
            var clicks = new List<BreadcrumbBarItemClickedEventArgs>();
            bar.ItemClicked += (_, args) => clicks.Add(args);
            window.Content = bar;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            bar.TemplateButtonCommand.Execute(root);
            InvokeButton(bar, 1).Invoke();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(new[] { 0, 1 }, clicks.Select(click => click.Index));
            Assert.Same(root, clicks[0].Item);
            Assert.Same(folder, clicks[1].Item);
        });

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public Task Click_PrefersTheItemAndFallsBackToNullAtMostOnce(bool acceptsItem, bool acceptsNull) =>
        ControlTestWindow.RunAsync(async window =>
        {
            ICommand command = Substitute.For<ICommand>();
            command.CanExecute("Root").Returns(acceptsItem);
            command.CanExecute(null).Returns(acceptsNull);
            var bar = new BreadcrumbBar { ItemsSource = new[] { "Root", "Current" }, Command = command };
            int clicks = 0;
            bar.ItemClicked += (_, _) => clicks++;
            window.Content = bar;
            await AssertTrailAsync(bar, "Root", "Current");

            InvokeButton(bar, 0).Invoke();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            Assert.Equal(1, clicks);
            command.ReceivedWithAnyArgs(acceptsItem || acceptsNull ? 1 : 0).Execute(null);
            if (acceptsItem || acceptsNull)
            {
                command.Received().Execute(acceptsItem ? "Root" : null);
            }
        });

    private static async Task AssertTrailAsync(BreadcrumbBar bar, params object[] expected)
    {
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.Equal(expected, bar.Items.Cast<object>());
        for (int index = 0; index < expected.Length; index++)
        {
            BreadcrumbBarItem item = Container(bar, index);
            bool last = index == expected.Length - 1;
            Assert.Same(expected[index], item.Content);
            Assert.Equal(last, item.IsLast);
            Assert.Equal(!last, TemplateButton(item).IsEnabled);
        }
    }

    private static BreadcrumbBarItem Container(BreadcrumbBar bar, int index) =>
        Assert.IsType<BreadcrumbBarItem>(bar.ItemContainerGenerator.ContainerFromIndex(index));

    private static Button TemplateButton(BreadcrumbBarItem item) =>
        Assert.IsType<Button>(item.Template.FindName("Button", item));

    private static IInvokeProvider InvokeButton(BreadcrumbBar bar, int index) =>
        Assert.IsAssignableFrom<IInvokeProvider>(
            UIElementAutomationPeer
                .CreatePeerForElement(TemplateButton(Container(bar, index)))
                .GetPattern(PatternInterface.Invoke)
        );

    private sealed record Segment(string Name);
}
