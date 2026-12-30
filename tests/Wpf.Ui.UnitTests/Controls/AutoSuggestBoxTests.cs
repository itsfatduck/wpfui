// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Threading;
using AutoSuggestBox = Wpf.Ui.Controls.AutoSuggestBox;
using TextBox = Wpf.Ui.Controls.TextBox;

namespace Wpf.Ui.UnitTests.Controls;

public class AutoSuggestBoxTests
{
    private sealed class TrackingBox : AutoSuggestBox
    {
        public int Acquired { get; private set; }

        public int Released { get; private set; }

        protected override void AcquireTemplateResources()
        {
            Acquired++;
            base.AcquireTemplateResources();
        }

        protected override void ReleaseTemplateResources()
        {
            Released++;
            base.ReleaseTemplateResources();
        }
    }

    [Fact]
    public Task DetachedTemplate_UsesOnlyTheCurrentEditorAfterAttachmentAndRetemplating() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new TrackingBox
            {
                Style = (Style)window.FindResource("DefaultUiAutoSuggestBoxStyle"),
                OriginalItemsSource = new[] { "Alpha", "Beta" },
            };
            Assert.True(box.ApplyTemplate());
            ControlTemplate detached = box.Template;
            box.Template = null;
            box.Template = detached;
            Assert.True(box.ApplyTemplate());
            Assert.Equal((0, 0), (box.Acquired, box.Released));
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            TextBox Editor() => Assert.IsType<TextBox>(box.Template.FindName("PART_TextBox", box));

            TextBox original = Editor();
            original.SetCurrentValue(TextBox.TextProperty, "alp");
            Assert.Equal("Alpha", Assert.Single(box.Items.Cast<string>()));
            Assert.True(box.IsSuggestionListOpen);
            box.IsSuggestionListOpen = false;

            int changes = 0;
            box.TextChanged += (_, _) => changes++;
            ControlTemplate template = box.Template;
            box.Template = null;
            box.Template = template;
            _ = box.ApplyTemplate();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal((2, 1), (box.Acquired, box.Released));
            TextBox current = Editor();
            Assert.NotSame(original, current);
            Assert.Equal(0, changes);
            original.SetCurrentValue(TextBox.TextProperty, "stale");
            Assert.Equal(0, changes);
            current.SetCurrentValue(TextBox.TextProperty, "bet");
            Assert.Equal(1, changes);
            Assert.Equal("Beta", Assert.Single(box.Items.Cast<string>()));
            current.SelectAll();
            current.SelectedText = "Alpha";
            Assert.Equal(2, changes);
            Assert.Equal("Alpha", box.Text);
            box.SetCurrentValue(AutoSuggestBox.TextProperty, "Beta");
            Assert.Equal("Beta", current.Text);
            Assert.Equal(3, changes);
            box.IsSuggestionListOpen = false;
            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal((2, 2), (box.Acquired, box.Released));
        });

    [Fact]
    public Task ReparentedBox_OnlyClosesSuggestionsWhenItsCurrentWindowMoves() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var box = new AutoSuggestBox();
            window.Content = box;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ControlTemplate template = box.Template;
            for (int i = 0; i < 2; i++)
            {
                box.Template = null;
                box.Template = template;
                _ = box.ApplyTemplate();
            }

            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var other = new Window
            {
                ShowActivated = false,
                ShowInTaskbar = false,
                Width = 320,
                Height = 120,
                Opacity = 0,
                Resources = window.Resources,
                Content = box,
            };
            try
            {
                other.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                box.IsSuggestionListOpen = true;
                window.Width += 20;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.True(box.IsSuggestionListOpen);

                other.Width += 20;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert.False(box.IsSuggestionListOpen);
            }
            finally
            {
                other.Close();
            }
        });
}
