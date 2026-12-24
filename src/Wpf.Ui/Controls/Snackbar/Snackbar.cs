// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Wpf.Ui.Input;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

/// <summary>
/// Snackbar inform user of a process that an app has performed or will perform. It appears temporarily, towards the bottom of the window.
/// </summary>
public class Snackbar : ContentControl, IAppearanceControl, IIconControl
{
    private static readonly TimeSpan CloseDuration = TimeSpan.FromMilliseconds(83);
    private AnimationClock? _fadeOut;
    private TaskCompletionSource? _closing;

    /// <summary>Identifies the <see cref="IsCloseButtonEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsCloseButtonEnabledProperty = DependencyProperty.Register(
        nameof(IsCloseButtonEnabled),
        typeof(bool),
        typeof(Snackbar),
        new PropertyMetadata(true)
    );

    /// <summary>Identifies the <see cref="SlideTransform"/> dependency property.</summary>
    public static readonly DependencyProperty SlideTransformProperty = DependencyProperty.Register(
        nameof(SlideTransform),
        typeof(TranslateTransform),
        typeof(Snackbar),
        new PropertyMetadata(null)
    );

    /// <summary>Identifies the <see cref="IsShown"/> dependency property.</summary>
    public static readonly DependencyProperty IsShownProperty = DependencyProperty.Register(
        nameof(IsShown),
        typeof(bool),
        typeof(Snackbar),
        new PropertyMetadata(false, (d, e) => (d as Snackbar)?.OnIsShownChanged(e))
    );

    /// <summary>Identifies the <see cref="Timeout"/> dependency property.</summary>
    public static readonly DependencyProperty TimeoutProperty = DependencyProperty.Register(
        nameof(Timeout),
        typeof(TimeSpan),
        typeof(Snackbar),
        new PropertyMetadata(TimeSpan.FromSeconds(2))
    );

    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title),
        typeof(object),
        typeof(Snackbar),
        new PropertyMetadata(null)
    );

    /// <summary>Identifies the <see cref="TitleTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty TitleTemplateProperty = DependencyProperty.Register(
        nameof(TitleTemplate),
        typeof(DataTemplate),
        typeof(Snackbar),
        new PropertyMetadata(null)
    );

    /// <summary>Identifies the <see cref="Icon"/> dependency property.</summary>
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon),
        typeof(IconElement),
        typeof(Snackbar),
        new PropertyMetadata(null, null, IconElement.Coerce)
    );

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance),
        typeof(ControlAppearance),
        typeof(Snackbar),
        new PropertyMetadata(ControlAppearance.Secondary)
    );

    /// <summary>Identifies the <see cref="TemplateButtonCommand"/> dependency property.</summary>
    public static readonly DependencyProperty TemplateButtonCommandProperty = DependencyProperty.Register(
        nameof(TemplateButtonCommand),
        typeof(IRelayCommand),
        typeof(Snackbar),
        new PropertyMetadata(null)
    );

    /// <summary>Identifies the <see cref="ContentForeground"/> dependency property.</summary>
    public static readonly DependencyProperty ContentForegroundProperty = DependencyProperty.Register(
        nameof(ContentForeground),
        typeof(Brush),
        typeof(Snackbar),
        new FrameworkPropertyMetadata(
            SystemColors.ControlTextBrush,
            FrameworkPropertyMetadataOptions.Inherits
        )
    );

    /// <summary>Identifies the <see cref="Opened"/> routed event.</summary>
    public static readonly RoutedEvent OpenedEvent = EventManager.RegisterRoutedEvent(
        nameof(Opened),
        RoutingStrategy.Bubble,
        typeof(TypedEventHandler<Snackbar, RoutedEventArgs>),
        typeof(Snackbar)
    );

    /// <summary>Identifies the <see cref="Closed"/> routed event.</summary>
    public static readonly RoutedEvent ClosedEvent = EventManager.RegisterRoutedEvent(
        nameof(Closed),
        RoutingStrategy.Bubble,
        typeof(TypedEventHandler<Snackbar, RoutedEventArgs>),
        typeof(Snackbar)
    );

    /// <summary>
    /// Gets or sets a value indicating whether the <see cref="Snackbar"/> close button should be visible.
    /// </summary>
    public bool IsCloseButtonEnabled
    {
        get => (bool)GetValue(IsCloseButtonEnabledProperty);
        set => SetValue(IsCloseButtonEnabledProperty, value);
    }

    /// <summary>
    /// Gets or sets the transform.
    /// </summary>
    public TranslateTransform? SlideTransform
    {
        get => (TranslateTransform?)GetValue(SlideTransformProperty);
        set => SetValue(SlideTransformProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the <see cref="Snackbar"/> is visible.
    /// </summary>
    public bool IsShown
    {
        get => (bool)GetValue(IsShownProperty);
        set => SetValue(IsShownProperty, value);
    }

    protected void OnIsShownChanged(DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
        {
            UpdateTransition(Motion.GetIsEnabled(this));
        }

        if ((bool)e.NewValue)
        {
            OnOpened();
        }
        else
        {
            OnClosed();
        }
    }

    /// <summary>
    /// Gets or sets a time for which the <see cref="Snackbar"/> should be visible.
    /// </summary>
    public TimeSpan Timeout
    {
        get => (TimeSpan)GetValue(TimeoutProperty);
        set => SetValue(TimeoutProperty, value);
    }

    /// <summary>
    /// Gets or sets the title of the <see cref="Snackbar"/>.
    /// </summary>
    public object? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>
    /// Gets or sets the title template of the <see cref="Snackbar"/>.
    /// </summary>
    public DataTemplate? TitleTemplate
    {
        get => (DataTemplate?)GetValue(TitleTemplateProperty);
        set => SetValue(TitleTemplateProperty, value);
    }

    /// <summary>
    /// Gets or sets the icon
    /// </summary>
    [Bindable(true)]
    [Category("Appearance")]
    public IconElement? Icon
    {
        get => (IconElement?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <inheritdoc />
    [Bindable(true)]
    [Category("Appearance")]
    public ControlAppearance Appearance
    {
        get => (ControlAppearance)GetValue(AppearanceProperty);
        set => SetValue(AppearanceProperty, value);
    }

    /// <summary>
    /// Gets or sets the foreground of the <see cref="ContentControl.Content"/>.
    /// </summary>
    [Bindable(true)]
    [Category("Appearance")]
    public Brush ContentForeground
    {
        get => (Brush)GetValue(ContentForegroundProperty);
        set => SetValue(ContentForegroundProperty, value);
    }

    /// <summary>
    /// Gets the command triggered after clicking the button in the template.
    /// </summary>
    public IRelayCommand TemplateButtonCommand => (IRelayCommand)GetValue(TemplateButtonCommandProperty);

    /// <summary>
    /// Occurs when the snackbar is about to open.
    /// </summary>
    public event TypedEventHandler<Snackbar, RoutedEventArgs> Opened
    {
        add => AddHandler(OpenedEvent, value);
        remove => RemoveHandler(OpenedEvent, value);
    }

    /// <summary>
    /// Occurs when the snackbar is about to close.
    /// </summary>
    public event TypedEventHandler<Snackbar, RoutedEventArgs> Closed
    {
        add => AddHandler(ClosedEvent, value);
        remove => RemoveHandler(ClosedEvent, value);
    }

    static Snackbar()
    {
        Motion.IsEnabledProperty.OverrideMetadata(
            typeof(Snackbar),
            new FrameworkPropertyMetadata(true, static (d, e) =>
            {
                if (e.NewValue is false)
                {
                    var bar = (Snackbar)d;
                    bar.UpdateTransition(false);
                    bar._closing?.TrySetResult();
                }
            })
        );
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Snackbar"/> class with a specified presenter.
    /// </summary>
    /// <param name="presenter">The <see cref="SnackbarPresenter"/> to manage the snackbar's display and interactions.</param>
    public Snackbar(SnackbarPresenter presenter)
    {
        Presenter = presenter;
        Loaded += (_, _) => UpdateTransition(Motion.GetIsEnabled(this));
        Unloaded += (_, _) => FinishFadeOut();

        SetValue(TemplateButtonCommandProperty, new RelayCommand<object>(_ => Hide()));
    }

    protected SnackbarPresenter Presenter { get; }

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (IsLoaded)
        {
            UpdateTransition(false);
        }
    }

    /// <summary>
    /// Shows the <see cref="Snackbar"/>
    /// </summary>
    public virtual void Show()
    {
        Show(false);
    }

    /// <summary>
    /// Shows the <see cref="Snackbar"/>
    /// </summary>
    public virtual void Show(bool immediately)
    {
        if (immediately)
        {
            _ = Presenter.ObserveAsync(Presenter.ImmediatelyDisplay(this));
        }
        else
        {
            Presenter.AddToQue(this);
        }
    }

    /// <summary>
    /// Shows the <see cref="Snackbar"/>.
    /// </summary>
    public virtual Task ShowAsync()
    {
        return ShowAsync(false);
    }

    /// <summary>
    /// Shows the <see cref="Snackbar"/>.
    /// </summary>
    public virtual async Task ShowAsync(bool immediately)
    {
        if (immediately)
        {
            await Presenter.ImmediatelyDisplay(this);
        }
        else
        {
            Presenter.AddToQue(this);
        }
    }

    /// <summary>
    /// Hides the <see cref="Snackbar"/>
    /// </summary>
    protected virtual void Hide()
    {
        if (Presenter.Content == this)
        {
            _ = Presenter.ObserveAsync(Presenter.HideCurrent());
        }
    }

    /// <summary>
    /// This virtual method is called when <see cref="Snackbar"/> is opening and it raises the <see cref="Opened"/> <see langword="event"/>.
    /// </summary>
    protected virtual void OnOpened()
    {
        RaiseEvent(new RoutedEventArgs(OpenedEvent, this));
    }

    /// <summary>
    /// This virtual method is called when <see cref="Snackbar"/> is closing and it raises the <see cref="Closed"/> <see langword="event"/>.
    /// </summary>
    protected virtual void OnClosed()
    {
        RaiseEvent(new RoutedEventArgs(ClosedEvent, this));
    }

    internal async Task WaitForCloseAsync(CancellationToken token)
    {
        if (!Motion.GetIsEnabled(this) || !Motion.GetIsEnabled(Presenter))
        {
            return;
        }

        var closing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration registration = token.Register(() => closing.TrySetCanceled(token));
        _closing = closing;
        DispatcherTimer? timer = null;
        try
        {
            // A custom template or a request before Loaded can have no clock to wait for.
            if (_fadeOut is null)
            {
                timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = CloseDuration };
                timer.Tick += (_, _) => closing.TrySetResult();
                timer.Start();
            }

            await closing.Task;
        }
        finally
        {
            timer?.Stop();
            if (_closing == closing)
            {
                _closing = null;
            }
        }
    }

    private void FinishFadeOut()
    {
        if (_fadeOut is not null)
        {
            _fadeOut.Completed -= OnFadeOutCompleted;
            _fadeOut = null;
            _closing?.TrySetResult();
        }
    }

    private void OnFadeOutCompleted(object? sender, EventArgs e)
    {
        if (sender == _fadeOut)
        {
            FinishFadeOut();
        }
    }

    private void UpdateTransition(bool animate)
    {
        FinishFadeOut();
        if (
            GetTemplateChild("CardBorderContainer") is not Grid frame
            || frame.RenderTransform is not TranslateTransform offset
            || BindingOperations.IsDataBound(frame, RenderTransformProperty)
            || BindingOperations.IsDataBound(frame, OpacityProperty)
            || BindingOperations.IsDataBound(offset, TranslateTransform.YProperty)
        )
        {
            return;
        }

        double opacity = frame.Opacity;
        double y = offset.Y;
        if (offset.IsFrozen)
        {
            offset = offset.Clone();
            frame.RenderTransform = offset;
        }

        frame.BeginAnimation(OpacityProperty, null);
        offset.BeginAnimation(TranslateTransform.YProperty, null);
        frame.Opacity = IsShown ? 1 : 0;
        offset.Y = IsShown ? 0 : 20;

        if (!animate || opacity == frame.Opacity)
        {
            return;
        }

        var fade = new DoubleAnimation(opacity, frame.Opacity, CloseDuration);
        AnimationClock clock = Motion.Animate(frame, fade, OpacityProperty);
        if (!IsShown)
        {
            // A Closed handler can remove the animation from the template before the clock finishes.
            _fadeOut = clock;
            clock.Completed += OnFadeOutCompleted;
        }

        TimeSpan duration = IsShown ? TimeSpan.FromMilliseconds(167) : CloseDuration;
        var slide = new DoubleAnimation(y, offset.Y, duration)
        {
            EasingFunction = new CubicEase { EasingMode = IsShown ? EasingMode.EaseOut : EasingMode.EaseIn },
        };
        Motion.Animate(offset, slide, TranslateTransform.YProperty);
    }
}
