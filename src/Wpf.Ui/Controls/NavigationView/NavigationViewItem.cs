// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

/* Based on Windows UI Library https://docs.microsoft.com/en-us/uwp/api/windows.ui.xaml.controls.navigationviewitem?view=winrt-22621 */

using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

/// <summary>
/// Represents the container for an item in a NavigationView control.
/// When needed, it can be used as a normal button with a <see cref="System.Windows.Controls.Primitives.ButtonBase.Click"/> action.
/// </summary>
[TemplatePart(Name = TemplateElementChevronGrid, Type = typeof(Grid))]
[TemplatePart(Name = SelectionIndicatorName, Type = typeof(Rectangle))]
[TemplatePart(Name = SubMenuItemsName, Type = typeof(NavigationViewItemsControl))]
[TemplatePart(Name = ExpandChevronName, Type = typeof(SymbolIcon))]
public class NavigationViewItem
    : System.Windows.Controls.Primitives.ButtonBase,
        INavigationViewItem,
        IIconControl
{
    protected const string TemplateElementChevronGrid = "PART_ChevronGrid";
    private const string SelectionIndicatorName = "PART_SelectionIndicator";
    private const string SubMenuItemsName = "PART_SubMenuItems";
    private const string ExpandChevronName = "PART_ExpandChevron";

    private static readonly DependencyPropertyKey MenuItemsPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(MenuItems),
        typeof(ObservableCollection<object>),
        typeof(NavigationViewItem),
        new PropertyMetadata(null)
    );

    /// <summary>Identifies the <see cref="MenuItems"/> dependency property.</summary>
    public static readonly DependencyProperty MenuItemsProperty = MenuItemsPropertyKey.DependencyProperty;

    /// <summary>Identifies the <see cref="MenuItemsSource"/> dependency property.</summary>
    public static readonly DependencyProperty MenuItemsSourceProperty = DependencyProperty.Register(
        nameof(MenuItemsSource),
        typeof(object),
        typeof(NavigationViewItem),
        new PropertyMetadata(null, OnMenuItemsSourceChanged)
    );

    /// <summary>Identifies the <see cref="HasMenuItems"/> dependency property.</summary>
    internal static readonly DependencyPropertyKey HasMenuItemsPropertyKey =
        DependencyProperty.RegisterReadOnly(
            nameof(HasMenuItems),
            typeof(bool),
            typeof(NavigationViewItem),
            new PropertyMetadata(false)
        );

    /// <summary>Identifies the <see cref="HasMenuItems"/> dependency property.</summary>
    public static readonly DependencyProperty HasMenuItemsProperty =
        HasMenuItemsPropertyKey.DependencyProperty;

    /// <summary>Identifies the <see cref="IsActive"/> dependency property.</summary>
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive),
        typeof(bool),
        typeof(NavigationViewItem),
        new PropertyMetadata(false, static (d, _) => ((NavigationViewItem)d).UpdateIndicator(true))
    );

    /// <summary>Identifies the <see cref="IsPaneOpen"/> dependency property.</summary>
    public static readonly DependencyProperty IsPaneOpenProperty = DependencyProperty.Register(
        nameof(IsPaneOpen),
        typeof(bool),
        typeof(NavigationViewItem),
        new PropertyMetadata(false, OnLabelChanged)
    );

    /// <summary>Identifies the <see cref="IsExpanded"/> dependency property.</summary>
    public static readonly DependencyProperty IsExpandedProperty = DependencyProperty.Register(
        nameof(IsExpanded),
        typeof(bool),
        typeof(NavigationViewItem),
        new PropertyMetadata(false, OnIsExpandedChanged)
    );

    /// <summary>Identifies the <see cref="Icon"/> dependency property.</summary>
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon),
        typeof(IconElement),
        typeof(NavigationViewItem),
        new PropertyMetadata(null, OnLabelChanged, IconElement.Coerce)
    );

    /// <summary>Identifies the <see cref="TargetPageTag"/> dependency property.</summary>
    public static readonly DependencyProperty TargetPageTagProperty = DependencyProperty.Register(
        nameof(TargetPageTag),
        typeof(string),
        typeof(NavigationViewItem),
        new PropertyMetadata(string.Empty, OnTargetChanged)
    );

    /// <summary>Identifies the <see cref="TargetPageType"/> dependency property.</summary>
    public static readonly DependencyProperty TargetPageTypeProperty = DependencyProperty.Register(
        nameof(TargetPageType),
        typeof(Type),
        typeof(NavigationViewItem),
        new PropertyMetadata(null, OnTargetChanged)
    );

    /// <summary>Identifies the <see cref="InfoBadge"/> dependency property.</summary>
    public static readonly DependencyProperty InfoBadgeProperty = DependencyProperty.Register(
        nameof(InfoBadge),
        typeof(InfoBadge),
        typeof(NavigationViewItem),
        new PropertyMetadata(null)
    );

    /// <summary>Identifies the <see cref="NavigationCacheMode"/> dependency property.</summary>
    public static readonly DependencyProperty NavigationCacheModeProperty = DependencyProperty.Register(
        nameof(NavigationCacheMode),
        typeof(NavigationCacheMode),
        typeof(NavigationViewItem),
        new FrameworkPropertyMetadata(NavigationCacheMode.Disabled)
    );

    /// <inheritdoc/>
    public IList MenuItems => (ObservableCollection<object>)GetValue(MenuItemsProperty);

    /// <inheritdoc/>
    [Bindable(true)]
    public object? MenuItemsSource
    {
        get => GetValue(MenuItemsSourceProperty);
        set
        {
            if (value is null)
            {
                ClearValue(MenuItemsSourceProperty);
            }
            else
            {
                SetValue(MenuItemsSourceProperty, value);
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether MenuItems.Count > 0
    /// </summary>
    [Browsable(false)]
    [ReadOnly(true)]
    public bool HasMenuItems
    {
        get => (bool)GetValue(HasMenuItemsProperty);
    }

    /// <inheritdoc />
    [Browsable(false)]
    [ReadOnly(true)]
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <inheritdoc />
    [Browsable(false)]
    [ReadOnly(true)]
    public bool IsExpanded
    {
        get => (bool)GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    [Browsable(false)]
    [ReadOnly(true)]
    public bool IsPaneOpen
    {
        get => (bool)GetValue(IsPaneOpenProperty);
        set => SetValue(IsPaneOpenProperty, value);
    }

    /// <inheritdoc />
    [Bindable(true)]
    [Category("Appearance")]
    public IconElement? Icon
    {
        get => (IconElement?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <inheritdoc />
    public string TargetPageTag
    {
        get => (string)GetValue(TargetPageTagProperty);
        set => SetValue(TargetPageTagProperty, value);
    }

    /// <inheritdoc />
    public Type? TargetPageType
    {
        get => (Type?)GetValue(TargetPageTypeProperty);
        set => SetValue(TargetPageTypeProperty, value);
    }

    public InfoBadge? InfoBadge
    {
        get => (InfoBadge?)GetValue(InfoBadgeProperty);
        set => SetValue(InfoBadgeProperty, value);
    }

    /// <inheritdoc/>
    public NavigationCacheMode NavigationCacheMode
    {
        get => (NavigationCacheMode)GetValue(NavigationCacheModeProperty);
        set => SetValue(NavigationCacheModeProperty, value);
    }

    /// <inheritdoc />
    public INavigationViewItem? NavigationViewItemParent { get; set; }

    /// <inheritdoc />
    public bool IsMenuElement { get; set; }

    /// <inheritdoc />
    public string Id { get; }

    protected Grid? ChevronGrid { get; set; }

    // An item can belong to a view before it is loaded, or while its parent is collapsed.
    internal WeakReference<NavigationView>? MenuOwner { get; set; }

    private NavigationView? _navigationView;
    private Rectangle? _indicator;
    private ScaleTransform? _scale;
    private DependencyProperty _scaleAxis = ScaleTransform.ScaleYProperty;
    private NavigationViewItemsControl? _subMenu;
    private RotateTransform? _rotation;

    static NavigationViewItem()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(NavigationViewItem),
            new FrameworkPropertyMetadata(typeof(NavigationViewItem))
        );
        ContentProperty.OverrideMetadata(typeof(NavigationViewItem), new FrameworkPropertyMetadata(OnLabelChanged));
        ToolTipProperty.OverrideMetadata(
            typeof(NavigationViewItem),
            new FrameworkPropertyMetadata(null, null, CoerceToolTip)
        );
        Motion.IsEnabledProperty.OverrideMetadata(
            typeof(NavigationViewItem),
            new FrameworkPropertyMetadata(static (d, e) =>
            {
                if (e.NewValue is false)
                {
                    ((NavigationViewItem)d).SettleVisuals();
                }
            })
        );
        NavigationView.NavigationParentProperty.OverrideMetadata(
            typeof(NavigationViewItem),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.Inherits,
                static (d, e) =>
                {
                    var item = (NavigationViewItem)d;
                    if (item.IsLoaded)
                    {
                        item.SetNavigationView(e.NewValue as NavigationView);
                    }
                    else if (
                        e.NewValue is NavigationView parent
                        && !BindingOperations.IsDataBound(item, IsPaneOpenProperty)
                    )
                    {
                        // The label's visibility affects the first measure, before Loaded can subscribe.
                        item.SetCurrentValue(IsPaneOpenProperty, parent.IsPaneOpen);
                    }
                }
            )
        );
    }

    public NavigationViewItem()
    {
        Id = Guid.NewGuid().ToString("n");

        Loaded += (_, _) => SetNavigationView(NavigationView.GetNavigationParent(this));
        Unloaded += (_, _) =>
        {
            SettleVisuals();
            SetNavigationView(null);
        };

        // Initialize the `Items` collection
        var menuItems = new ObservableCollection<object>();
        menuItems.CollectionChanged += OnMenuItems_CollectionChanged;
        SetValue(MenuItemsPropertyKey, menuItems);
    }

    public NavigationViewItem(Type targetPageType)
        : this()
    {
        SetValue(TargetPageTypeProperty, targetPageType);
    }

    public NavigationViewItem(string name, Type targetPageType)
        : this(targetPageType)
    {
        SetValue(ContentProperty, name);
    }

    public NavigationViewItem(string name, SymbolRegular icon, Type targetPageType)
        : this(targetPageType)
    {
        SetValue(ContentProperty, name);
        SetValue(IconProperty, new SymbolIcon { Symbol = icon });
    }

    public NavigationViewItem(string name, SymbolRegular icon, Type targetPageType, IList menuItems)
        : this(name, icon, targetPageType)
    {
        SetValue(MenuItemsSourceProperty, menuItems);
    }

    /// <summary>
    /// Correctly activates
    /// </summary>
    public virtual void Activate(INavigationView navigationView)
    {
        SetCurrentValue(IsActiveProperty, true);

        if (!navigationView.IsPaneOpen && NavigationViewItemParent is not null)
        {
            NavigationViewItemParent.Activate(navigationView);
        }

        if (NavigationViewItemParent is not null)
        {
            if (
                navigationView.IsPaneOpen
                && navigationView.PaneDisplayMode != NavigationViewPaneDisplayMode.Top
            )
            {
                NavigationViewItemParent.IsExpanded = true;
            }
            else
            {
                NavigationViewItemParent.IsExpanded = false;
            }
        }

        if (
            Icon is SymbolIcon symbolIcon
            && navigationView.PaneDisplayMode == NavigationViewPaneDisplayMode.LeftFluent
        )
        {
            symbolIcon.Filled = true;
        }
    }

    /// <summary>
    /// Correctly deactivates
    /// </summary>
    public virtual void Deactivate(INavigationView navigationView)
    {
        SetCurrentValue(IsActiveProperty, false);
        NavigationViewItemParent?.Deactivate(navigationView);

        if (!navigationView.IsPaneOpen && HasMenuItems)
        {
            SetCurrentValue(IsExpandedProperty, false);
        }

        if (
            Icon is SymbolIcon symbolIcon
            && navigationView.PaneDisplayMode == NavigationViewPaneDisplayMode.LeftFluent
        )
        {
            symbolIcon.Filled = false;
        }
    }

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        ChevronGrid = GetTemplateChild(TemplateElementChevronGrid) as Grid;
        _indicator = GetTemplateChild(SelectionIndicatorName) as Rectangle;
        _subMenu = GetTemplateChild(SubMenuItemsName) as NavigationViewItemsControl;
        SettleVisuals();
        CoerceValue(ToolTipProperty);
    }

    protected override void OnTemplateChanged(ControlTemplate oldTemplate, ControlTemplate newTemplate)
    {
        SettleVisuals();
        ChevronGrid = null;
        _indicator = null;
        _scale = null;
        _subMenu = null;
        _rotation = null;
        base.OnTemplateChanged(oldTemplate, newTemplate);
    }

    private static void OnLabelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        d.CoerceValue(ToolTipProperty);

    private static object? CoerceToolTip(DependencyObject d, object? value)
    {
        var item = (NavigationViewItem)d;
        if (
            value is null
            && item._navigationView?.PaneDisplayMode == NavigationViewPaneDisplayMode.Left
            && !item.IsPaneOpen
            && item.NavigationViewItemParent is null
            && item.Icon is not null
            && item.Content is string text
            && !string.IsNullOrWhiteSpace(text)
            && BindingOperations.GetBindingExpressionBase(item, ToolTipProperty)?.Status
                is null or BindingStatus.Detached
        )
        {
            return text;
        }

        return value;
    }

    private void SettleVisuals()
    {
        UpdateIndicator(false);
        UpdateExpansion(false);
    }

    private void UpdateExpansion(bool animate)
    {
        if (_subMenu is not { } items)
        {
            return;
        }

        animate = animate && IsLoaded && Motion.GetIsEnabled(this);
        Transition(items, OpacityProperty, IsExpanded ? 1 : 0, 167, animate && IsExpanded);

        if (
            _rotation is null
            && GetTemplateChild(ExpandChevronName) is SymbolIcon { RenderTransform: RotateTransform angle } chevron
        )
        {
            if (angle.IsFrozen)
            {
                if (!IsExpanded && angle.Angle == 0)
                {
                    return;
                }

                chevron.RenderTransform = angle = angle.Clone();
            }

            _rotation = angle;
        }

        if (_rotation is not null)
        {
            Transition(_rotation, RotateTransform.AngleProperty, IsExpanded ? -180 : 0, 167, animate);
        }
    }

    private void UpdateIndicator(bool animate)
    {
        if (_indicator is not { } indicator)
        {
            return;
        }

        animate = animate && IsLoaded && Motion.GetIsEnabled(this);
        Transition(indicator, OpacityProperty, IsActive ? 1 : 0, 200, animate);

        if (_scale is null && animate && indicator.RenderTransform == Transform.Identity)
        {
            // WPF clears template dimensions before OnTemplateChanged can stop the animation.
            _scaleAxis = indicator.Width > indicator.Height
                ? ScaleTransform.ScaleXProperty
                : ScaleTransform.ScaleYProperty;
            _scale = new ScaleTransform();
            _scale.SetValue(_scaleAxis, IsActive ? 0.25 : 1);
            indicator.RenderTransform = _scale;
        }

        if (_scale is not null)
        {
            Transition(_scale, _scaleAxis, IsActive ? 1 : 0.25, 250, animate);
        }
    }

    private static void Transition<T>(
        T target,
        DependencyProperty property,
        double end,
        int duration,
        bool animate
    )
        where T : DependencyObject, IAnimatable
    {
        var current = (double)target.GetValue(property);
        if (current == end && !target.HasAnimatedProperties)
        {
            return;
        }

        // The template part needs a persistent base value when the animation clock stops.
        target.SetValue(property, end);
        if (animate && current != end)
        {
            var transition = new DoubleAnimation(current, end, TimeSpan.FromMilliseconds(duration))
            {
                EasingFunction = new CircleEase { EasingMode = EasingMode.EaseOut },
            };
            Motion.Animate(target, transition, property);
        }
        else
        {
            target.BeginAnimation(property, null);
        }
    }

    /// <inheritdoc />
    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);

        if (string.IsNullOrWhiteSpace(TargetPageTag) && Content is not null)
        {
            SetCurrentValue(
                TargetPageTagProperty,
                Content as string ?? Content.ToString()?.ToLower().Trim() ?? string.Empty
            );
        }
    }

    /// <inheritdoc />
    protected override void OnClick()
    {
        if (NavigationView.GetNavigationParent(this) is not { } navigationView)
        {
            return;
        }

        if (
            HasMenuItems
            && (navigationView.IsPaneOpen || navigationView.PaneDisplayMode == NavigationViewPaneDisplayMode.Top)
        )
        {
            SetCurrentValue(IsExpandedProperty, !IsExpanded);
        }

        if (TargetPageType is not null)
        {
            navigationView.OnNavigationViewItemClick(this);
        }
        else if (
            AutomationPeer.ListenerExists(AutomationEvents.InvokePatternOnInvoked)
            && UIElementAutomationPeer.CreatePeerForElement(this) is { } peer
            && peer.GetPattern(PatternInterface.Invoke) is not null
        )
        {
            peer.RaiseAutomationEvent(AutomationEvents.InvokePatternOnInvoked);
        }

        base.OnClick();
    }

    /// <summary>
    /// Is called when mouse is clicked down.
    /// </summary>
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if (!HasMenuItems || e.LeftButton != MouseButtonState.Pressed)
        {
            base.OnMouseDown(e);
            return;
        }

        if (NavigationView.GetNavigationParent(this) is not { } navigationView)
        {
            return;
        }

        if (
            !navigationView.IsPaneOpen
            || navigationView.PaneDisplayMode != NavigationViewPaneDisplayMode.Left
            || ChevronGrid is null
        )
        {
            base.OnMouseDown(e);
            return;
        }

        var mouseOverChevron = ActualWidth < e.GetPosition(this).X + ChevronGrid.ActualWidth;
        if (!mouseOverChevron)
        {
            base.OnMouseDown(e);
            return;
        }

        SetCurrentValue(IsExpandedProperty, !IsExpanded);

        for (int i = 0; i < MenuItems.Count; i++)
        {
            object? menuItem = MenuItems[i];

            if (menuItem is not INavigationViewItem { IsActive: true })
            {
                continue;
            }

            if (IsExpanded)
            {
                Deactivate(navigationView);
            }
            else
            {
                Activate(navigationView);
            }

            break;
        }

        e.Handled = true;
    }

    internal void InvokeFromAutomation() => OnClick();

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new NavigationViewItemAutomationPeer(this);
    }

    private static void OnIsExpandedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var item = (NavigationViewItem)d;
        item.UpdateExpansion(true);
        if (UIElementAutomationPeer.FromElement(item) is NavigationViewItemAutomationPeer peer)
        {
            peer.NotifyExpansion((bool)e.NewValue);
        }
    }

    private void OnMenuItems_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        SetValue(HasMenuItemsPropertyKey, MenuItems.Count > 0);
        if (e.OldItems is not null)
        {
            foreach (INavigationViewItem item in e.OldItems.OfType<INavigationViewItem>())
            {
                if (item.NavigationViewItemParent == this && !MenuItems.Contains(item))
                {
                    item.NavigationViewItemParent = null;
                }
            }
        }

        if (e.NewItems is not null)
        {
            foreach (INavigationViewItem item in e.NewItems.OfType<INavigationViewItem>())
            {
                item.NavigationViewItemParent = this;
            }
        }

        RefreshMenuOwner();
    }

    private static void OnMenuItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var item = (NavigationViewItem)d;
        NavigationView.ChangeItemsSource(item.MenuItems, e, item.OnMenuSourceChanged);
    }

    private void OnMenuSourceChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        NavigationView.SynchronizeItems(MenuItems, MenuItemsSource, e);

    private static void OnTargetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((NavigationViewItem)d).RefreshMenuOwner();

    private void RefreshMenuOwner()
    {
        if (MenuOwner is not null && MenuOwner.TryGetTarget(out NavigationView? owner))
        {
            owner.RefreshMenuItems();
        }
    }

    private void SetNavigationView(NavigationView? navigationView)
    {
        if (_navigationView == navigationView)
        {
            return;
        }

        if (_navigationView is not null)
        {
            _navigationView.PaneOpened -= OnPaneChanged;
            _navigationView.PaneClosed -= OnPaneChanged;
        }

        _navigationView = navigationView;
        if (navigationView is not null)
        {
            navigationView.PaneOpened += OnPaneChanged;
            navigationView.PaneClosed += OnPaneChanged;
            SetCurrentValue(IsPaneOpenProperty, navigationView.IsPaneOpen);
        }

        CoerceValue(ToolTipProperty);
    }

    private void OnPaneChanged(NavigationView sender, RoutedEventArgs args)
    {
        if (args.OriginalSource == _navigationView)
        {
            SetCurrentValue(IsPaneOpenProperty, args.RoutedEvent == NavigationView.PaneOpenedEvent);
        }
    }
}
