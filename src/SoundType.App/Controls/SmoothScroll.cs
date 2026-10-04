using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SoundType.App.Controls;

/// <summary>
/// Frame-synced eased mouse-wheel scrolling for a <see cref="ScrollViewer"/>.
/// Wheel notches move a target offset; each rendered frame moves the real offset part of the
/// way there, so scrolling glides instead of jumping. When the viewer is already at its edge the
/// wheel event is left unhandled so an outer scroller can take it.
/// </summary>
public static class SmoothScroll
{
    private const double PixelsPerNotch = 96;
    private const double TimeConstantSeconds = 0.075;

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(SmoothScroll), new PropertyMetadata(false, OnIsEnabledChanged));

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(ScrollState), typeof(SmoothScroll));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    /// <summary>Stops any glide in progress, e.g. before the list content is replaced.</summary>
    public static void Stop(ScrollViewer viewer) => (viewer.GetValue(StateProperty) as ScrollState)?.Stop();

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            ScrollState state = new(viewer);
            viewer.SetValue(StateProperty, state);
            viewer.PreviewMouseWheel += state.OnMouseWheel;
            viewer.Unloaded += state.OnUnloaded;
        }
        else if (viewer.GetValue(StateProperty) is ScrollState state)
        {
            state.Stop();
            viewer.PreviewMouseWheel -= state.OnMouseWheel;
            viewer.Unloaded -= state.OnUnloaded;
            viewer.ClearValue(StateProperty);
        }
    }

    private sealed class ScrollState(ScrollViewer viewer)
    {
        private double _target;
        private TimeSpan _lastFrame;
        private bool _running;

        public void OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled || viewer.ScrollableHeight <= 0 || InnerViewerCanScroll(e))
            {
                return;
            }

            double start = _running ? _target : viewer.VerticalOffset;
            bool atEdge = e.Delta > 0 ? start <= 0 : start >= viewer.ScrollableHeight;
            if (atEdge && !_running)
            {
                return; // let a parent scroller handle it
            }

            _target = Math.Clamp(start - e.Delta / 120.0 * PixelsPerNotch, 0, viewer.ScrollableHeight);
            e.Handled = true;
            if (!_running)
            {
                _running = true;
                _lastFrame = TimeSpan.Zero;
                CompositionTarget.Rendering += OnRendering;
            }
        }

        // Preview events tunnel from the window inward, so an outer page scroller sees the wheel
        // before a list inside it. Leave the event for the inner scroller while it can still move.
        private bool InnerViewerCanScroll(MouseWheelEventArgs e)
        {
            DependencyObject? node = e.OriginalSource as DependencyObject;
            while (node is not null && !ReferenceEquals(node, viewer))
            {
                if (node is ScrollViewer inner && inner.ScrollableHeight > 0 &&
                    (e.Delta > 0 ? inner.VerticalOffset > 0 : inner.VerticalOffset < inner.ScrollableHeight))
                {
                    return true;
                }

                node = node is Visual or System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(node)
                    : LogicalTreeHelper.GetParent(node);
            }

            return false;
        }

        public void OnUnloaded(object sender, RoutedEventArgs e) => Stop();

        public void Stop()
        {
            if (_running)
            {
                _running = false;
                CompositionTarget.Rendering -= OnRendering;
            }
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            TimeSpan now = e is RenderingEventArgs args ? args.RenderingTime : TimeSpan.Zero;
            double dt = _lastFrame == TimeSpan.Zero ? 1 / 60.0 : Math.Clamp((now - _lastFrame).TotalSeconds, 0, 0.1);
            if (now == _lastFrame && _lastFrame != TimeSpan.Zero)
            {
                return; // Rendering can fire more than once per frame
            }

            _lastFrame = now;
            _target = Math.Clamp(_target, 0, viewer.ScrollableHeight);
            double current = viewer.VerticalOffset;
            double next = current + (_target - current) * (1 - Math.Exp(-dt / TimeConstantSeconds));
            if (Math.Abs(_target - next) < 0.5)
            {
                next = _target;
                Stop();
            }

            viewer.ScrollToVerticalOffset(next);
        }
    }
}
