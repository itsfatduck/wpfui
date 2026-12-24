// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Wpf.Ui.Animations;
using Wpf.Ui.Controls;
using Wpf.Ui.Hardware;

namespace Wpf.Ui.UnitTests.Controls;

public class NavigationMotionTests
{
    [Fact]
    public Task DisableDuringNavigation_StopsOnlyTheHostAndDoesNotReplay() =>
        ControlTestWindow.RunAsync(async window =>
        {
            NavigationViewContentPresenter frame = await CreateFrameAsync(window);
            var scale = new ScaleTransform(2, 3);
            var page = new Page { RenderTransform = scale, DataContext = 0.6 };
            page.SetBinding(UIElement.OpacityProperty, new Binding());
            scale.BeginAnimation(
                ScaleTransform.ScaleXProperty,
                new DoubleAnimation(2, 4, TimeSpan.FromMinutes(1))
            );
            ContentPresenter host = await NavigateAsync(frame, page);
            Assert.Equal(CanAnimate, host.HasAnimatedProperties);
            Assert.Equal(CanAnimate, host.RenderTransform.HasAnimatedProperties);
            Assert.Same(scale, page.RenderTransform);
            Assert.Equal(0.6, page.Opacity);

            Transform offset = host.RenderTransform;
            var anchor = new Border { RenderTransformOrigin = new Point(0.2, 0.4) };
            host.SetBinding(
                UIElement.RenderTransformOriginProperty,
                new Binding(nameof(anchor.RenderTransformOrigin)) { Source = anchor }
            );
            Motion.SetIsEnabled(window, false);
            Assert.False(Motion.GetIsEnabled(frame));
            Assert.Equal(1, host.Opacity);
            Assert.True(host.RenderTransform.Value.IsIdentity);
            await ControlTestWindow.NextFrameAsync();
            AssertSettled(host);
            Assert.False(offset.HasAnimatedProperties);
            Assert.True(BindingOperations.IsDataBound(host, UIElement.RenderTransformOriginProperty));
            Assert.Equal(anchor.RenderTransformOrigin, host.RenderTransformOrigin);
            page.DataContext = 0.8;
            await Dispatcher.Yield(DispatcherPriority.DataBind);
            Assert.Equal(0.8, page.Opacity);
            Assert.True(scale.HasAnimatedProperties);

            var next = new Page();
            ScrollViewer.SetCanContentScroll(next, false);
            host = await NavigateAsync(frame, next);
            Assert.False(frame.IsDynamicScrollViewerEnabled);
            AssertSettled(host);
            AssertSettled(next);
            Motion.SetIsEnabled(window, true);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertSettled(host);
            AssertSettled(next);
        });

    [Fact]
    public Task ConsecutiveVisits_AnimateOnlyTheCurrentHostAndAxis() =>
        ControlTestWindow.RunAsync(async window =>
        {
            NavigationViewContentPresenter frame = await CreateFrameAsync(window);
            ContentPresenter first = await NavigateAsync(frame, new Page());
            Assert.True(frame.IsDynamicScrollViewerEnabled);
            Assert.Same(first, await NavigateAsync(frame, new Page()));
            await ControlTestWindow.NextFrameAsync();
            Assert.Equal(CanAnimate, first.Opacity < 1);
            Assert.Equal(CanAnimate, first.RenderTransform.Value.OffsetY > 0);

            frame.Transition = Transition.SlideRight;
            var plain = new Page();
            ScrollViewer.SetCanContentScroll(plain, false);
            ContentPresenter second = await NavigateAsync(frame, plain);
            Assert.NotSame(first, second);
            AssertSettled(first);
            Assert.False(second.HasAnimatedProperties);
            await ControlTestWindow.NextFrameAsync();
            Assert.Equal(CanAnimate, second.RenderTransform.Value.OffsetX > 0);
            Assert.Equal(0, second.RenderTransform.Value.OffsetY);

            frame.Transition = Transition.FadeIn;
            var another = new Page();
            ScrollViewer.SetCanContentScroll(another, false);
            Assert.Same(second, await NavigateAsync(frame, another));
            Assert.Equal(CanAnimate, second.HasAnimatedProperties);
            Assert.False(second.RenderTransform.HasAnimatedProperties);

            frame.Transition = Transition.None;
            AssertSettled(await NavigateAsync(frame, new Page()));
            AssertSettled(second);
        });

    [Fact]
    public Task TemplateChangeAndUnload_StopDetachedHosts() =>
        ControlTestWindow.RunAsync(async window =>
        {
            NavigationViewContentPresenter frame = await CreateFrameAsync(window);
            ContentPresenter first = await NavigateAsync(frame, new Page());

            frame.Template = new ControlTemplate(typeof(NavigationViewContentPresenter))
            {
                VisualTree = new FrameworkElementFactory(typeof(ContentPresenter), "PART_FrameCP"),
            };
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertSettled(first);
            ContentPresenter second = await NavigateAsync(frame, new Page());
            Assert.Equal(CanAnimate, second.HasAnimatedProperties);
            window.Content = null;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertSettled(second);
            window.Content = frame;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertSettled(second);
        });

    [Fact]
    public Task DisableAfterHostSetsCurrentTransform_KeepsItsPosition() =>
        ControlTestWindow.RunAsync(async window =>
        {
            NavigationViewContentPresenter frame = await CreateFrameAsync(window);
            ContentPresenter host = await NavigateAsync(frame, new Page());
            var scale = new ScaleTransform(2, 3);
            var origin = new Point(0.25, 0.75);

            host.SetCurrentValue(UIElement.RenderTransformProperty, scale);
            host.SetCurrentValue(UIElement.RenderTransformOriginProperty, origin);
            Motion.SetIsEnabled(window, false);
            await ControlTestWindow.NextFrameAsync();

            Assert.Same(scale, host.RenderTransform);
            Assert.Equal(origin, host.RenderTransformOrigin);
        });

    [Fact]
    public Task DisableAfterHostReplacesTransition_PreservesItsAnimationAndBinding() =>
        ControlTestWindow.RunAsync(async window =>
        {
            NavigationViewContentPresenter frame = await CreateFrameAsync(window);
            ContentPresenter host = await NavigateAsync(frame, new Page());
            var source = new Border { RenderTransform = new ScaleTransform(2, 3) };
            host.SetBinding(
                UIElement.RenderTransformProperty,
                new Binding(nameof(source.RenderTransform)) { Source = source }
            );
            host.BeginAnimation(
                UIElement.OpacityProperty,
                new DoubleAnimation(0.4, 0.4, TimeSpan.FromMinutes(1))
            );

            Motion.SetIsEnabled(window, false);
            await ControlTestWindow.NextFrameAsync();
            Assert.Same(source.RenderTransform, host.RenderTransform);
            Assert.True(host.HasAnimatedProperties);
            Assert.Equal(0.4, host.Opacity);
        });

    [Fact]
    public Task CustomHost_RetainsItsBindingsAndTransform() =>
        ControlTestWindow.RunAsync(async window =>
        {
            var source = new Border { Opacity = 0.6, RenderTransform = new TranslateTransform(4, 7) };
            var part = new FrameworkElementFactory(typeof(ContentPresenter), "PART_FrameCP");
            part.SetBinding(
                UIElement.OpacityProperty,
                new Binding(nameof(source.Opacity)) { Source = source }
            );
            part.SetBinding(
                UIElement.RenderTransformProperty,
                new Binding(nameof(source.RenderTransform)) { Source = source }
            );
            var frame = new NavigationViewContentPresenter
            {
                TransitionDuration = 10000,
                Template = new ControlTemplate(typeof(NavigationViewContentPresenter)) { VisualTree = part },
            };
            window.Content = frame;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ContentPresenter host = await NavigateAsync(frame, new Page());
            Assert.Same(source.RenderTransform, host.RenderTransform);
            Assert.False(host.RenderTransform.HasAnimatedProperties);
            Assert.Equal(0.6, host.Opacity);

            Motion.SetIsEnabled(window, false);
            source.RenderTransform = new ScaleTransform(2, 3);
            source.Opacity = 0.8;
            await Dispatcher.Yield(DispatcherPriority.DataBind);
            Assert.Same(source.RenderTransform, host.RenderTransform);
            Assert.Equal(0.8, host.Opacity);
        });

    private static bool CanAnimate => HardwareAcceleration.IsSupported(RenderingTier.PartialAcceleration);

    private static async Task<NavigationViewContentPresenter> CreateFrameAsync(Window window)
    {
        var frame = new NavigationViewContentPresenter { TransitionDuration = 10000 };
        window.Content = frame;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        return frame;
    }

    private static async Task<ContentPresenter> NavigateAsync(NavigationViewContentPresenter frame, Page page)
    {
        Assert.True(frame.Navigate(page));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.Same(page, frame.Content);
        return Assert.IsType<ContentPresenter>(frame.Template.FindName("PART_FrameCP", frame));
    }

    private static void AssertSettled(UIElement element)
    {
        Assert.False(element.HasAnimatedProperties);
        Assert.Equal(1, element.Opacity);
        Assert.False(element.RenderTransform.HasAnimatedProperties);
        Assert.True(element.RenderTransform.Value.IsIdentity);
    }
}
