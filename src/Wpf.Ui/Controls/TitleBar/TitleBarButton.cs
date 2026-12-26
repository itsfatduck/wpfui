// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using Windows.Win32;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

public class TitleBarButton : Wpf.Ui.Controls.Button
{
    /// <summary>Identifies the <see cref="ButtonType"/> dependency property.</summary>
    public static readonly DependencyProperty ButtonTypeProperty = DependencyProperty.Register(
        nameof(ButtonType),
        typeof(TitleBarButtonType),
        typeof(TitleBarButton),
        new PropertyMetadata(TitleBarButtonType.Unknown, OnButtonTypeChanged)
    );

    /// <summary>Identifies the <see cref="ButtonsForeground"/> dependency property.</summary>
    public static readonly DependencyProperty ButtonsForegroundProperty = DependencyProperty.Register(
        nameof(ButtonsForeground),
        typeof(Brush),
        typeof(TitleBarButton),
        new FrameworkPropertyMetadata(
            SystemColors.ControlTextBrush,
            FrameworkPropertyMetadataOptions.Inherits,
            OnButtonsForegroundChanged
        )
    );

    /// <summary>Identifies the <see cref="MouseOverButtonsForeground"/> dependency property.</summary>
    public static readonly DependencyProperty MouseOverButtonsForegroundProperty =
        DependencyProperty.Register(
            nameof(MouseOverButtonsForeground),
            typeof(Brush),
            typeof(TitleBarButton),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.Inherits,
                OnMouseOverButtonsForegroundChanged
            )
        );

    /// <summary>Identifies the <see cref="RenderButtonsForeground"/> dependency property.</summary>
    public static readonly DependencyProperty RenderButtonsForegroundProperty = DependencyProperty.Register(
        nameof(RenderButtonsForeground),
        typeof(Brush),
        typeof(TitleBarButton),
        new FrameworkPropertyMetadata(
            SystemColors.ControlTextBrush,
            FrameworkPropertyMetadataOptions.Inherits
        )
    );

    /// <summary>
    /// Gets or sets the type of the button.
    /// </summary>
    public TitleBarButtonType ButtonType
    {
        get => (TitleBarButtonType)GetValue(ButtonTypeProperty);
        set => SetValue(ButtonTypeProperty, value);
    }

    /// <summary>
    /// Gets or sets the foreground of the navigation buttons.
    /// </summary>
    public Brush ButtonsForeground
    {
        get => (Brush)GetValue(ButtonsForegroundProperty);
        set => SetValue(ButtonsForegroundProperty, value);
    }

    /// <summary>
    /// Gets or sets the foreground of the navigation buttons when moused over.
    /// </summary>
    public Brush? MouseOverButtonsForeground
    {
        get => (Brush?)GetValue(MouseOverButtonsForegroundProperty);
        set => SetValue(MouseOverButtonsForegroundProperty, value);
    }

    public Brush RenderButtonsForeground
    {
        get => (Brush)GetValue(RenderButtonsForegroundProperty);
        set => SetValue(RenderButtonsForegroundProperty, value);
    }

    public bool IsHovered { get; private set; }

    private uint _returnValue;

    private bool _isClickedDown;

    static TitleBarButton()
    {
        MouseOverBackgroundProperty.OverrideMetadata(
            typeof(TitleBarButton),
            new PropertyMetadata(OnMouseOverBackgroundChanged)
        );
    }

    public TitleBarButton()
    {
        IsEnabledChanged += OnAvailabilityChanged;
        IsVisibleChanged += OnAvailabilityChanged;
    }

    private void OnAvailabilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false)
        {
            RemoveHover();
        }
    }

    private static void OnMouseOverBackgroundChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TitleBarButton { IsHovered: true } button)
        {
            button.SetCurrentValue(BackgroundProperty, e.NewValue);
        }
    }

    private static void OnButtonsForegroundChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((TitleBarButton)d).UpdateForeground();
    }

    private static void OnMouseOverButtonsForegroundChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e
    )
    {
        if (d is TitleBarButton { IsHovered: true } button)
        {
            button.UpdateForeground();
        }
    }

    private void UpdateForeground()
    {
        SetCurrentValue(
            RenderButtonsForegroundProperty,
            IsHovered && MouseOverButtonsForeground is Brush hoverBrush ? hoverBrush : ButtonsForeground
        );
    }

    /// <summary>
    /// Forces button background to change.
    /// </summary>
    public void Hover()
    {
        if (IsHovered)
        {
            return;
        }

        IsHovered = true;
        SetCurrentValue(BackgroundProperty, MouseOverBackground);
        UpdateForeground();
    }

    /// <summary>
    /// Forces button background to change.
    /// </summary>
    public void RemoveHover()
    {
        _isClickedDown = false;
        if (!IsHovered)
        {
            return;
        }

        IsHovered = false;
        SetCurrentValue(BackgroundProperty, Brushes.Transparent);
        UpdateForeground();
    }

    /// <summary>
    /// Invokes click on the button.
    /// </summary>
    public void InvokeClick()
    {
        _isClickedDown = false;
        if (
            IsEnabled
            && new ButtonAutomationPeer(this).GetPattern(PatternInterface.Invoke)
                is IInvokeProvider invokeProvider
        )
        {
            invokeProvider.Invoke();
        }
    }

    internal bool ReactToHwndHook(uint msg, IntPtr lParam, out IntPtr returnIntPtr)
    {
        returnIntPtr = IntPtr.Zero;

        if (!IsVisible || !IsEnabled)
        {
            if (IsVisible && msg == PInvoke.WM_NCHITTEST && this.IsMouseOverElement(lParam))
            {
                returnIntPtr = (IntPtr)PInvoke.HTCLIENT;
                return true;
            }

            return false;
        }

        switch (msg)
        {
            case PInvoke.WM_NCHITTEST:
                if (this.IsMouseOverElement(lParam))
                {
                    Hover();
                    returnIntPtr = (IntPtr)_returnValue;
                    return true;
                }

                RemoveHover();
                return false;
            case PInvoke.WM_NCMOUSELEAVE: // Mouse leaves the window
                RemoveHover();
                return false;
            case PInvoke.WM_NCLBUTTONDOWN when this.IsMouseOverElement(lParam): // Left button clicked down
                _isClickedDown = true;
                return true;
            case PInvoke.WM_NCLBUTTONUP when _isClickedDown:
                if (!this.IsMouseOverElement(lParam))
                {
                    RemoveHover();
                    return false;
                }

                InvokeClick();
                return true;
            default:
                return false;
        }
    }

    private static void OnButtonTypeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TitleBarButton titleBarButton)
        {
            return;
        }

        titleBarButton.OnButtonTypeChanged(e);
    }

    protected void OnButtonTypeChanged(DependencyPropertyChangedEventArgs e)
    {
        var buttonType = (TitleBarButtonType)e.NewValue;

        _returnValue = buttonType switch
        {
            TitleBarButtonType.Unknown => PInvoke.HTNOWHERE,
            TitleBarButtonType.Help => PInvoke.HTHELP,
            TitleBarButtonType.Minimize => PInvoke.HTMINBUTTON,
            TitleBarButtonType.Close => PInvoke.HTCLOSE,
            TitleBarButtonType.Restore => PInvoke.HTMAXBUTTON,
            TitleBarButtonType.Maximize => PInvoke.HTMAXBUTTON,
            _ => throw new ArgumentOutOfRangeException(
                "e.NewValue",
                buttonType,
                $"Unsupported button type: {buttonType}."
            ),
        };
    }
}
