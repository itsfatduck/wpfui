// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using Wpf.Ui.Controls;

namespace Wpf.Ui;

/// <summary>
/// A service that provides methods related to displaying the <see cref="Snackbar"/>.
/// </summary>
public class SnackbarService : ISnackbarService
{
    private SnackbarPresenter? _presenter;

    private Snackbar? _snackbar;

    /// <inheritdoc />
    public TimeSpan DefaultTimeOut { get; set; } = TimeSpan.FromSeconds(5);

    /// <inheritdoc />
    public void SetSnackbarPresenter(SnackbarPresenter contentPresenter)
    {
        if (_presenter != contentPresenter)
        {
            _snackbar = null;
            _presenter = contentPresenter;
        }
    }

    /// <inheritdoc />
    public SnackbarPresenter? GetSnackbarPresenter()
    {
        return _presenter;
    }

    /// <inheritdoc />
    public void Show(
        string title,
        string message,
        ControlAppearance appearance,
        IconElement? icon,
        TimeSpan timeout
    )
    {
        if (_presenter is null)
        {
            throw new InvalidOperationException("The SnackbarPresenter was never set");
        }

        TimeSpan duration = timeout == TimeSpan.Zero ? DefaultTimeOut : timeout;

        // A presenter override can inspect the request before it calls the base implementation.
        if (_presenter.GetType() != typeof(SnackbarPresenter))
        {
            var messageBar = new Snackbar(_presenter);
            Populate(messageBar, CancellationToken.None);
            messageBar.Show(true);
            return;
        }

        _snackbar ??= new Snackbar(_presenter);
        _ = _presenter.ObserveAsync(_presenter.PresentAsync(_snackbar, Populate));

        void Populate(Snackbar bar, CancellationToken token)
        {
            Set(Snackbar.TitleProperty, title);
            Set(System.Windows.Controls.ContentControl.ContentProperty, message);
            Set(Snackbar.AppearanceProperty, appearance);
            Set(Snackbar.IconProperty, icon);
            Set(Snackbar.TimeoutProperty, duration);

            void Set(DependencyProperty property, object? value)
            {
                // A binding or property listener can synchronously request another message.
                token.ThrowIfCancellationRequested();
                bar.SetCurrentValue(property, value);
            }
        }
    }
}
