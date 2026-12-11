namespace Synesthesia_Audio.Core;

public readonly record struct PdfDisplaySize(double Width, double Height);

/// <summary>
/// Pure zoom, viewport sizing, swipe direction, and bounded LRU page-cache helpers for the PDF booklet viewer.
/// </summary>
public static class PdfReaderState
{
    public const double MinZoom = 1.0;
    public const double MaxZoom = 3.0;
    public const double ZoomStep = 0.5;
    public const double DoubleTapZoom = 2.0;

    public static double ClampZoom(double zoom)
    {
        if (double.IsNaN(zoom) || double.IsInfinity(zoom))
            return MinZoom;
        return Math.Clamp(Math.Round(zoom, 2), MinZoom, MaxZoom);
    }

    public static double StepZoomIn(double current) =>
        ClampZoom(Math.Floor((ClampZoom(current) + 0.001) / ZoomStep) * ZoomStep + ZoomStep);

    public static double StepZoomOut(double current) =>
        ClampZoom(Math.Ceiling((ClampZoom(current) - 0.001) / ZoomStep) * ZoomStep - ZoomStep);

    public static double ToggleDoubleTapZoom(double current) =>
        ClampZoom(current) > 1.15 ? MinZoom : DoubleTapZoom;

    /// <summary>Two crisp render buckets so pinch/zoom doesn't thrash the native PdfRenderer.</summary>
    public static int GetRenderWidthPx(double zoom) => ClampZoom(zoom) > 1.55 ? 2200 : 1400;

    public static int GetSwipePageDelta(bool swipedLeft, bool isRtl) =>
        isRtl ? (swipedLeft ? -1 : 1) : (swipedLeft ? 1 : -1);

    public static int ClampPageIndex(int index, int pageCount) =>
        pageCount <= 0 ? 0 : Math.Clamp(index, 0, pageCount - 1);

    public static PdfDisplaySize ComputeDisplaySize(
        double viewportWidth,
        double viewportHeight,
        double pageAspectHeightOverWidth,
        double zoom)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0)
            return new PdfDisplaySize(0, 0);

        var aspect = pageAspectHeightOverWidth > 0.05 && !double.IsNaN(pageAspectHeightOverWidth) && !double.IsInfinity(pageAspectHeightOverWidth)
            ? pageAspectHeightOverWidth
            : 1.414;

        var fitWidth = viewportWidth;
        var fitHeight = fitWidth * aspect;

        if (fitHeight > viewportHeight)
        {
            fitHeight = viewportHeight;
            fitWidth = fitHeight / aspect;
        }

        var scale = ClampZoom(zoom);
        return new PdfDisplaySize(Math.Round(fitWidth * scale, 1), Math.Round(fitHeight * scale, 1));
    }
}

/// <summary>
/// Thread-safe bounded LRU cache for recently rendered PDF pages.
/// </summary>
public sealed class PdfPageCache<T>
{
    private readonly int _capacity;
    private readonly object _gate = new();
    private readonly Dictionary<string, LinkedListNode<(string Key, T Value)>> _map = new(StringComparer.Ordinal);
    private readonly LinkedList<(string Key, T Value)> _lru = new();

    public PdfPageCache(int capacity = 5) => _capacity = Math.Max(1, capacity);

    public int Count
    {
        get
        {
            lock (_gate) return _map.Count;
        }
    }

    public bool TryGet(string key, out T value)
    {
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                value = node.Value.Value;
                return true;
            }
        }

        value = default!;
        return false;
    }

    public void Set(string key, T value)
    {
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var existing))
            {
                _lru.Remove(existing);
                existing.Value = (key, value);
                _lru.AddFirst(existing);
                return;
            }

            var node = new LinkedListNode<(string, T)>((key, value));
            _lru.AddFirst(node);
            _map[key] = node;

            while (_map.Count > _capacity && _lru.Last is { } oldest)
            {
                _lru.RemoveLast();
                _map.Remove(oldest.Value.Key);
            }
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _map.Clear();
            _lru.Clear();
        }
    }
}
