// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

/* Based on Windows UI Library */

using System.Runtime.ExceptionServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Navigation;
using System.Windows.Threading;
using Wpf.Ui.Abstractions.Controls;
using Wpf.Ui.Animations;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

public class NavigationViewContentPresenter : Frame
{
    /// <summary>Identifies the <see cref="TransitionDuration"/> dependency property.</summary>
    public static readonly DependencyProperty TransitionDurationProperty = DependencyProperty.Register(
        nameof(TransitionDuration),
        typeof(int),
        typeof(NavigationViewContentPresenter),
        new FrameworkPropertyMetadata(200)
    );

    /// <summary>Identifies the <see cref="Transition"/> dependency property.</summary>
    public static readonly DependencyProperty TransitionProperty = DependencyProperty.Register(
        nameof(Transition),
        typeof(Transition),
        typeof(NavigationViewContentPresenter),
        new FrameworkPropertyMetadata(Transition.FadeInWithSlide)
    );

    /// <summary>Identifies the <see cref="IsDynamicScrollViewerEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsDynamicScrollViewerEnabledProperty =
        DependencyProperty.Register(
            nameof(IsDynamicScrollViewerEnabled),
            typeof(bool),
            typeof(NavigationViewContentPresenter),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsMeasure)
        );

    [Bindable(true)]
    [Category("Appearance")]
    public int TransitionDuration
    {
        get => (int)GetValue(TransitionDurationProperty);
        set => SetValue(TransitionDurationProperty, value);
    }

    /// <summary>
    /// Gets or sets type of <see cref="NavigationViewContentPresenter"/> transitions during navigation.
    /// </summary>
    public Transition Transition
    {
        get => (Transition)GetValue(TransitionProperty);
        set => SetValue(TransitionProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the dynamic scroll viewer is enabled.
    /// </summary>
    public bool IsDynamicScrollViewerEnabled
    {
        get => (bool)GetValue(IsDynamicScrollViewerEnabledProperty);
        protected set => SetValue(IsDynamicScrollViewerEnabledProperty, value);
    }

    static NavigationViewContentPresenter()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(NavigationViewContentPresenter),
            new FrameworkPropertyMetadata(typeof(NavigationViewContentPresenter))
        );

        NavigationUIVisibilityProperty.OverrideMetadata(
            typeof(NavigationViewContentPresenter),
            new FrameworkPropertyMetadata(NavigationUIVisibility.Hidden)
        );

        SandboxExternalContentProperty.OverrideMetadata(
            typeof(NavigationViewContentPresenter),
            new FrameworkPropertyMetadata(true)
        );

        JournalOwnershipProperty.OverrideMetadata(
            typeof(NavigationViewContentPresenter),
            new FrameworkPropertyMetadata(JournalOwnership.UsesParentJournal)
        );

        Motion.IsEnabledProperty.OverrideMetadata(
            typeof(NavigationViewContentPresenter),
            new FrameworkPropertyMetadata(OnTransitionInvalidated)
        );

        TemplateProperty.OverrideMetadata(
            typeof(NavigationViewContentPresenter),
            new FrameworkPropertyMetadata(OnTransitionInvalidated)
        );

        if (
            ScrollViewer.CanContentScrollProperty.GetMetadata(typeof(Page))
            == ScrollViewer.CanContentScrollProperty.DefaultMetadata
        )
        {
            ScrollViewer.CanContentScrollProperty.OverrideMetadata(
                typeof(Page),
                new FrameworkPropertyMetadata(true)
            );
        }
    }

    private INavigationAware? _activeView;
    private INavigationAware? _activeModel;
    private (ContentPresenter Host, AnimationClock? Fade, TranslateTransform? Offset)? _transition;

    public NavigationViewContentPresenter()
    {
        Loaded += (_, _) => SetActiveContent(Content);
        Unloaded += (_, _) =>
        {
            StopTransition();
            SetActiveContent(null);
        };
        Navigating += (_, args) =>
        {
            if (args.Navigator == this && args.Content is not null)
            {
                OnNavigating(args);
            }
        };

        Navigated += (_, args) =>
        {
            if (args.Navigator != this)
            {
                return;
            }

            StopTransition();
            if (IsLoaded)
            {
                SetActiveContent(args.Content);
            }

            if (args.Content is not null)
            {
                OnNavigated(args);
            }
        };
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if (e.ChangedButton is MouseButton.XButton1 or MouseButton.XButton2)
        {
            e.Handled = true;
            return;
        }

        base.OnMouseDown(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F5)
        {
            e.Handled = true;
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    protected virtual void OnNavigating(System.Windows.Navigation.NavigatingCancelEventArgs eventArgs)
    {
        // Another handler can still cancel this request. Notify the page only on Navigated.
    }

    protected virtual void OnNavigated(NavigationEventArgs eventArgs)
    {
        if (eventArgs.Content is not DependencyObject dependencyObject)
        {
            return;
        }

        ValueSource scrollMode = DependencyPropertyHelper.GetValueSource(
            this,
            IsDynamicScrollViewerEnabledProperty
        );
        if (scrollMode.BaseValueSource == BaseValueSource.Default)
        {
            SetCurrentValue(
                IsDynamicScrollViewerEnabledProperty,
                ScrollViewer.GetCanContentScroll(dependencyObject)
            );
        }

        if (
            dependencyObject is not UIElement
            || !Motion.GetIsEnabled(this)
            || Transition == Transition.None
            || TransitionDuration < 10
        )
        {
            return;
        }

        // Changing the scroll mode can replace the frame template for this visit.
        _ = ApplyTemplate();
        if (
            GetTemplateChild("PART_FrameCP") is ContentPresenter host
            && IsDefault(host, OpacityProperty)
            && IsDefault(host, RenderTransformProperty)
            && IsDefault(host, RenderTransformOriginProperty)
            && TransitionAnimationProvider.ApplyTransition(
                host,
                Transition,
                TransitionDuration,
                HandoffBehavior.Compose,
                out AnimationClock? fade
            )
        )
        {
            _transition = (host, fade, host.RenderTransform as TranslateTransform);
        }

        static bool IsDefault(ContentPresenter host, DependencyProperty property)
        {
            // WPF detaches a removed fade on the next tick. The next visit can compose with it now.
            ValueSource source = DependencyPropertyHelper.GetValueSource(host, property);
            return source.BaseValueSource == BaseValueSource.Default
                && !source.IsCurrent
                && (!source.IsAnimated || property == OpacityProperty);
        }
    }

    private static void OnTransitionInvalidated(
        DependencyObject sender,
        DependencyPropertyChangedEventArgs _
    ) => ((NavigationViewContentPresenter)sender).StopTransition();

    private void StopTransition()
    {
        if (_transition is not { } active)
        {
            return;
        }

        _transition = null;
        if (active.Fade?.Controller is { } controller)
        {
            controller.SeekAlignedToLastTick(
                active.Fade.Timeline.Duration.TimeSpan,
                TimeSeekOrigin.BeginTime
            );
            controller.Remove();
        }

        if (active.Offset is { } offset)
        {
            offset.BeginAnimation(TranslateTransform.XProperty, null);
            offset.BeginAnimation(TranslateTransform.YProperty, null);
            if (ReferenceEquals(active.Host.RenderTransform, offset))
            {
                active.Host.InvalidateProperty(RenderTransformProperty);
            }
        }
    }

    private void SetActiveContent(object? content)
    {
        INavigationAware? view = content as INavigationAware;
        INavigationAware? model = content switch
        {
            INavigableView<object> { ViewModel: INavigationAware vm } when view is null => vm,
            FrameworkElement { DataContext: INavigationAware dataContext } => dataContext,
            _ => null,
        };

        if (ReferenceEquals(view, model))
        {
            model = null;
        }

        // Keep the recipients of the accepted visit even if its DataContext later changes.
        INavigationAware? oldView = _activeView;
        INavigationAware? oldModel = _activeModel;
        _activeView = view;
        _activeModel = model;

        // Preserve WPF UI's To-before-From order without waiting on page initialization.
        if (view is not null && !ReferenceEquals(view, oldView))
        {
            _ = NotifyAsync(Dispatcher, view, entering: true);
        }

        if (model is not null && !ReferenceEquals(model, oldModel))
        {
            _ = NotifyAsync(Dispatcher, model, entering: true);
        }

        if (oldView is not null && !ReferenceEquals(oldView, view))
        {
            _ = NotifyAsync(Dispatcher, oldView, entering: false);
        }

        if (oldModel is not null && !ReferenceEquals(oldModel, model))
        {
            _ = NotifyAsync(Dispatcher, oldModel, entering: false);
        }
    }

    private static async Task NotifyAsync(Dispatcher dispatcher, INavigationAware target, bool entering)
    {
        Task? notification = null;
        try
        {
            notification = entering ? target.OnNavigatedToAsync() : target.OnNavigatedFromAsync();
            await notification;
        }
        catch (OperationCanceledException) when (notification?.IsCanceled == true)
        {
            // Cancellation belongs to the page, not to a later navigation.
        }
        catch (Exception error)
        {
            // Synchronous and asynchronous failures both use WPF's UI exception path.
            _ = dispatcher.BeginInvoke(new Action(ExceptionDispatchInfo.Capture(error).Throw));
        }
    }
}
