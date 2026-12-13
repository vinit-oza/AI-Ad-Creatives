using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media.Animation;
using System.Numerics;
using Windows.UI.ViewManagement;

namespace AdCreativeTester.Helpers;

/// <summary>
/// Central place for page transitions, press springs, and appear animations.
/// Respects the Windows "Animation effects" setting (UISettings.AnimationsEnabled).
/// </summary>
public static class AnimationHelper
{
    private static readonly UISettings UiSettings = new();

    public static bool AnimationsEnabled => UiSettings.AnimationsEnabled;

    public static NavigationTransitionInfo CreatePageTransition()
    {
        if (!AnimationsEnabled)
        {
            return new SuppressNavigationTransitionInfo();
        }

        return new SlideNavigationTransitionInfo
        {
            Effect = SlideNavigationTransitionEffect.FromRight
        };
    }

    public static void AttachPressAnimation(UIElement element)
    {
        element.PointerPressed += (_, _) => ScaleTo(element, 0.97f, 180);
        element.PointerReleased += (_, _) => ScaleTo(element, 1f, 220);
        element.PointerCaptureLost += (_, _) => ScaleTo(element, 1f, 220);
        element.PointerExited += (_, _) => ScaleTo(element, 1f, 220);
    }

    public static void PlayAppearAnimation(UIElement element, int staggerIndex = 0)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;

        if (!AnimationsEnabled)
        {
            visual.Opacity = 1f;
            visual.Offset = Vector3.Zero;
            return;
        }

        visual.Opacity = 0f;
        visual.Offset = new Vector3(0, 8, 0);

        var delay = TimeSpan.FromMilliseconds(40 * staggerIndex);
        var duration = TimeSpan.FromMilliseconds(280);
        var easing = compositor.CreateCubicBezierEasingFunction(
            new Vector2(0.2f, 0.9f),
            new Vector2(0.2f, 1f));

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 1f, easing);
        fade.Duration = duration;
        fade.DelayTime = delay;

        var rise = compositor.CreateVector3KeyFrameAnimation();
        rise.InsertKeyFrame(1f, Vector3.Zero, easing);
        rise.Duration = duration;
        rise.DelayTime = delay;

        visual.StartAnimation("Opacity", fade);
        visual.StartAnimation("Offset", rise);
    }

    public static void ScaleTo(UIElement element, float scale, double durationMs)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;

        if (!AnimationsEnabled)
        {
            visual.Scale = new Vector3(scale, scale, 1f);
            return;
        }

        visual.CenterPoint = new Vector3(
            (float)element.ActualSize.X / 2f,
            (float)element.ActualSize.Y / 2f,
            0f);

        var animation = compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(1f, new Vector3(scale, scale, 1f));
        animation.Duration = TimeSpan.FromMilliseconds(Math.Clamp(durationMs, 120, 400));
        visual.StartAnimation("Scale", animation);
    }
}
