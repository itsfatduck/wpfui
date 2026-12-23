// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

/// <summary>
/// The modified password control.
/// </summary>
public class PasswordBox : TextBox
{
    private bool _updatingDisplay;

    /// <summary>
    /// Identifies the <see cref="Password"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty PasswordProperty = DependencyProperty.Register(
        nameof(Password),
        typeof(string),
        typeof(PasswordBox),
        new PropertyMetadata(string.Empty, OnPasswordChanged)
    );

    /// <summary>
    /// Identifies the <see cref="PasswordChar"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty PasswordCharProperty = DependencyProperty.Register(
        nameof(PasswordChar),
        typeof(char),
        typeof(PasswordBox),
        new PropertyMetadata('*', OnPasswordCharChanged)
    );

    /// <summary>
    /// Identifies the <see cref="IsPasswordRevealed"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty IsPasswordRevealedProperty = DependencyProperty.Register(
        nameof(IsPasswordRevealed),
        typeof(bool),
        typeof(PasswordBox),
        new PropertyMetadata(false, OnIsPasswordRevealedChanged)
    );

    /// <summary>
    /// Identifies the <see cref="RevealButtonEnabled"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty RevealButtonEnabledProperty = DependencyProperty.Register(
        nameof(RevealButtonEnabled),
        typeof(bool),
        typeof(PasswordBox),
        new PropertyMetadata(true)
    );

    /// <summary>
    /// Identifies the <see cref="PasswordChanged"/> routed event.
    /// </summary>
    public static readonly RoutedEvent PasswordChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(PasswordChanged),
        RoutingStrategy.Bubble,
        typeof(RoutedEventHandler),
        typeof(PasswordBox)
    );

    /// <summary>
    /// Initializes a new instance of the <see cref="PasswordBox"/> class.
    /// </summary>
    public PasswordBox()
    {
        // Changing the default metadata alone leaves the TextBox undo history active.
        SetCurrentValue(IsUndoEnabledProperty, false);
    }

    /// <summary>
    /// Gets or sets the actual password (not asterisks).
    /// </summary>
    public string Password
    {
        get => (string)GetValue(PasswordProperty);
        set => SetValue(PasswordProperty, value);
    }

    /// <summary>
    /// Gets or sets the character used to mask the password.
    /// </summary>
    public char PasswordChar
    {
        get => (char)GetValue(PasswordCharProperty);
        set => SetValue(PasswordCharProperty, value);
    }

    /// <summary>
    /// Gets a value indicating whether the password is currently revealed.
    /// </summary>
    public bool IsPasswordRevealed
    {
        get => (bool)GetValue(IsPasswordRevealedProperty);
        private set => SetValue(IsPasswordRevealedProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the password reveal button is enabled.
    /// </summary>
    public bool RevealButtonEnabled
    {
        get => (bool)GetValue(RevealButtonEnabledProperty);
        set => SetValue(RevealButtonEnabledProperty, value);
    }

    /// <summary>
    /// Occurs when the password content changes.
    /// </summary>
    public event RoutedEventHandler PasswordChanged
    {
        add => AddHandler(PasswordChangedEvent, value);
        remove => RemoveHandler(PasswordChangedEvent, value);
    }

    /// <inheritdoc/>
    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        SetPlaceholderTextVisibility();
        RevealClearButton();

        if (_updatingDisplay)
        {
            return;
        }

        string edited = IsPasswordRevealed ? Text : ApplyMaskedEdit(e.Changes);
        if (edited != Password)
        {
            SetCurrentValue(PasswordProperty, edited);
        }
        else if (!IsPasswordRevealed)
        {
            UpdateDisplay();
        }

        base.OnTextChanged(e);
    }

    /// <summary>
    /// Called when the <see cref="Password"/> property changes.
    /// </summary>
    protected virtual void OnPasswordChanged() => RaiseEvent(new RoutedEventArgs(PasswordChangedEvent));

    /// <summary>
    /// Called when the <see cref="PasswordChar"/> property changes.
    /// </summary>
    protected virtual void OnPasswordCharChanged()
    {
        if (!IsPasswordRevealed)
        {
            UpdateDisplay();
        }
    }

    /// <summary>
    /// Called when the <see cref="IsPasswordRevealed"/> property changes.
    /// </summary>
    protected virtual void OnIsPasswordRevealedChanged() => UpdateDisplay();

    /// <inheritdoc/>
    protected override void OnTemplateButtonClick(string? parameter)
    {
        if (parameter == "reveal")
        {
            SetCurrentValue(IsPasswordRevealedProperty, !IsPasswordRevealed);
            _ = Focus();
            CaretIndex = Text.Length;
        }
        else
        {
            base.OnTemplateButtonClick(parameter);
        }
    }

    private string ApplyMaskedEdit(ICollection<TextChange> changes)
    {
        string password = Password ?? string.Empty;
        foreach (TextChange change in changes)
        {
            if (change.RemovedLength > 0)
            {
                password = password.Remove(change.Offset, change.RemovedLength);
            }

            if (change.AddedLength > 0)
            {
                password = password.Insert(change.Offset, Text.Substring(change.Offset, change.AddedLength));
            }
        }

        return password;
    }

    private void UpdateDisplay()
    {
        string password = Password ?? string.Empty;
        string display = IsPasswordRevealed ? password : new string(PasswordChar, password.Length);
        if (Text == display)
        {
            return;
        }

        int start = SelectionStart;
        int length = SelectionLength;
        _updatingDisplay = true;
        try
        {
            SetCurrentValue(TextProperty, display);
            Select(start, length);
        }
        finally
        {
            _updatingDisplay = false;
        }
    }

    /// <summary>
    /// Handles changes to the <see cref="Password"/> dependency property.
    /// </summary>
    /// <param name="dependencyObject">The <see cref="DependencyObject"/> that raised the event.</param>
    /// <param name="e">The <see cref="DependencyPropertyChangedEventArgs"/> containing the event data.</param>
    private static void OnPasswordChanged(
        DependencyObject dependencyObject,
        DependencyPropertyChangedEventArgs e
    )
    {
        if (dependencyObject is PasswordBox passwordBox)
        {
            passwordBox.UpdateDisplay();
            passwordBox.OnPasswordChanged();
        }
    }

    /// <summary>
    /// Handles changes to the <see cref="PasswordChar"/> dependency property.
    /// </summary>
    /// <param name="dependencyObject">The <see cref="DependencyObject"/> instance where the change occurred.</param>
    /// <param name="e">Event data that contains information about the property change.</param>
    private static void OnPasswordCharChanged(
        DependencyObject dependencyObject,
        DependencyPropertyChangedEventArgs e
    )
    {
        if (dependencyObject is PasswordBox passwordBox)
        {
            passwordBox.OnPasswordCharChanged();
        }
    }

    /// <summary>
    /// Handles changes to the <see cref="IsPasswordRevealed"/> dependency property.
    /// </summary>
    /// <param name="dependencyObject">The <see cref="DependencyObject"/> instance where the property changed.</param>
    /// <param name="e">The <see cref="DependencyPropertyChangedEventArgs"/> containing the old and new values.</param>
    private static void OnIsPasswordRevealedChanged(
        DependencyObject dependencyObject,
        DependencyPropertyChangedEventArgs e
    )
    {
        if (dependencyObject is PasswordBox passwordBox)
        {
            passwordBox.OnIsPasswordRevealedChanged();
        }
    }
}
