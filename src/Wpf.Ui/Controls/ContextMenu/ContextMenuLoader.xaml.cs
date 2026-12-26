// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

namespace Wpf.Ui.Controls;

/// <summary>Shares the menu template with WPF's built-in text editors.</summary>
public partial class ContextMenuLoader : ResourceDictionary
{
    /// <summary>Initializes a new instance of the <see cref="ContextMenuLoader"/> class.</summary>
    public ContextMenuLoader()
    {
        MergedDictionaries.Add(
            new ResourceDictionary
            {
                Source = new Uri("/Wpf.Ui;component/Controls/ContextMenu/ContextMenu.xaml", UriKind.Relative),
            }
        );

        // WPF looks up implicit styles by exact type, including its private editor menu.
        Type? editor = typeof(System.Windows.Controls.ContextMenu).Assembly.GetType(
            "System.Windows.Documents.TextEditorContextMenu+EditorContextMenu"
        );
        if (editor is not null)
        {
            Add(editor, new Style(editor, (Style)this["UiContextMenu"]));
        }
    }
}
