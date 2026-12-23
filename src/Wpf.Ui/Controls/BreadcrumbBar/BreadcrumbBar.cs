// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

/* Based on Windows UI Library
   Copyright(c) Microsoft Corporation.All rights reserved. */

using System.Collections.Specialized;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Wpf.Ui.Input;

// ReSharper disable once CheckNamespace
namespace Wpf.Ui.Controls;

/// <summary>
/// The <see cref="BreadcrumbBar"/> control provides the direct path of pages or folders to the current location.
/// </summary>
/// <example>
/// <code lang="xml">
/// &lt;ui:BreadcrumbBar x:Name="BreadcrumbBar" /&gt;
/// </code>
/// </example>
[StyleTypedProperty(Property = nameof(ItemContainerStyle), StyleTargetType = typeof(BreadcrumbBarItem))]
public class BreadcrumbBar : System.Windows.Controls.ItemsControl
{
    private BreadcrumbBarItem? _lastContainer;

    /// <summary>Identifies the <see cref="Command"/> dependency property.</summary>
    public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
        nameof(Command),
        typeof(ICommand),
        typeof(BreadcrumbBar),
        new PropertyMetadata(null)
    );

    /// <summary>Identifies the <see cref="TemplateButtonCommand"/> dependency property.</summary>
    public static readonly DependencyProperty TemplateButtonCommandProperty = DependencyProperty.Register(
        nameof(TemplateButtonCommand),
        typeof(IRelayCommand),
        typeof(BreadcrumbBar),
        new PropertyMetadata(null)
    );

    /// <summary>
    /// Gets the <see cref="RelayCommand{T}"/> triggered after clicking
    /// </summary>
    public IRelayCommand TemplateButtonCommand => (IRelayCommand)GetValue(TemplateButtonCommandProperty);

    /// <summary>Identifies the <see cref="ItemClicked"/> routed event.</summary>
    public static readonly RoutedEvent ItemClickedEvent = EventManager.RegisterRoutedEvent(
        nameof(ItemClicked),
        RoutingStrategy.Bubble,
        typeof(TypedEventHandler<BreadcrumbBar, BreadcrumbBarItemClickedEventArgs>),
        typeof(BreadcrumbBar)
    );

    /// <summary>
    /// Gets or sets custom command executed after selecting the item.
    /// </summary>
    [Bindable(true)]
    [Category("Action")]
    [Localizability(LocalizationCategory.NeverLocalize)]
    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    /// <summary>
    /// Occurs when an item is clicked in the <see cref="BreadcrumbBar"/>.
    /// </summary>
    public event TypedEventHandler<BreadcrumbBar, BreadcrumbBarItemClickedEventArgs> ItemClicked
    {
        add => AddHandler(ItemClickedEvent, value);
        remove => RemoveHandler(ItemClickedEvent, value);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BreadcrumbBar"/> class.
    /// </summary>
    public BreadcrumbBar()
    {
        SetValue(TemplateButtonCommandProperty, new RelayCommand<object>(OnTemplateButtonClick));

        ItemContainerGenerator.StatusChanged += ItemContainerGeneratorOnStatusChanged;
    }

    protected virtual void OnItemClicked(object item, int index)
    {
        var args = new BreadcrumbBarItemClickedEventArgs(ItemClickedEvent, this, item, index);
        RaiseEvent(args);

        ICommand? command = Command;
        if (command?.CanExecute(item) == true)
        {
            command.Execute(item);
        }
        else if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
        }
    }

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        return item is BreadcrumbBarItem;
    }

    protected override DependencyObject GetContainerForItemOverride()
    {
        return new BreadcrumbBarItem();
    }

    protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        UpdateLastContainer();
    }

    private void ItemContainerGeneratorOnStatusChanged(object? sender, EventArgs e)
    {
        if (ItemContainerGenerator.Status == GeneratorStatus.ContainersGenerated)
        {
            UpdateLastContainer();
        }
    }

    private void UpdateLastContainer()
    {
        BreadcrumbBarItem? last =
            Items.Count == 0
                ? null
                : ItemContainerGenerator.ContainerFromIndex(Items.Count - 1) as BreadcrumbBarItem;
        if (ReferenceEquals(_lastContainer, last))
        {
            return;
        }

        _lastContainer?.SetCurrentValue(BreadcrumbBarItem.IsLastProperty, false);
        _lastContainer = last;
        last?.SetCurrentValue(BreadcrumbBarItem.IsLastProperty, true);
    }

    private void OnTemplateButtonClick(object? obj)
    {
        int index;
        if (obj is ButtonBase { TemplatedParent: BreadcrumbBarItem container })
        {
            index = ItemContainerGenerator.IndexFromContainer(container);
            obj = container.Content;
        }
        else
        {
            index = Items.IndexOf(obj);
        }

        if (obj is null)
        {
            throw new ArgumentNullException("Item content is null");
        }

        if (index >= 0)
        {
            OnItemClicked(obj, index);
        }
    }
}
