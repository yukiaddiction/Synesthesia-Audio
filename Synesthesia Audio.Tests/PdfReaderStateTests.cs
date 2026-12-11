using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class PdfReaderStateTests
{
    [Theory]
    [InlineData(0.2, 1.0)]
    [InlineData(1.0, 1.0)]
    [InlineData(1.756, 1.76)]
    [InlineData(5.0, 3.0)]
    [InlineData(double.NaN, 1.0)]
    [InlineData(double.PositiveInfinity, 1.0)]
    public void ClampZoom_enforces_valid_bounds(double input, double expected)
    {
        Assert.Equal(expected, PdfReaderState.ClampZoom(input));
    }

    [Fact]
    public void StepZoom_in_and_out_align_to_half_steps()
    {
        Assert.Equal(1.5, PdfReaderState.StepZoomIn(1.0));
        Assert.Equal(2.0, PdfReaderState.StepZoomIn(1.5));
        Assert.Equal(2.5, PdfReaderState.StepZoomIn(2.0));
        Assert.Equal(3.0, PdfReaderState.StepZoomIn(2.5));
        Assert.Equal(3.0, PdfReaderState.StepZoomIn(3.0));

        Assert.Equal(2.5, PdfReaderState.StepZoomOut(3.0));
        Assert.Equal(2.0, PdfReaderState.StepZoomOut(2.5));
        Assert.Equal(1.5, PdfReaderState.StepZoomOut(2.0));
        Assert.Equal(1.0, PdfReaderState.StepZoomOut(1.5));
        Assert.Equal(1.0, PdfReaderState.StepZoomOut(1.0));
    }

    [Fact]
    public void ToggleDoubleTapZoom_toggles_between_fit_and_2x()
    {
        Assert.Equal(2.0, PdfReaderState.ToggleDoubleTapZoom(1.0));
        Assert.Equal(2.0, PdfReaderState.ToggleDoubleTapZoom(1.1));
        Assert.Equal(1.0, PdfReaderState.ToggleDoubleTapZoom(1.5));
        Assert.Equal(1.0, PdfReaderState.ToggleDoubleTapZoom(2.0));
    }

    [Fact]
    public void RenderWidthPx_buckets_low_and_high_zoom()
    {
        Assert.Equal(1400, PdfReaderState.GetRenderWidthPx(1.0));
        Assert.Equal(1400, PdfReaderState.GetRenderWidthPx(1.5));
        Assert.Equal(2200, PdfReaderState.GetRenderWidthPx(2.0));
        Assert.Equal(2200, PdfReaderState.GetRenderWidthPx(3.0));
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, false, -1)]
    [InlineData(true, true, -1)]
    [InlineData(false, true, 1)]
    public void SwipePageDelta_respects_reading_direction(bool swipedLeft, bool isRtl, int expectedDelta)
    {
        Assert.Equal(expectedDelta, PdfReaderState.GetSwipePageDelta(swipedLeft, isRtl));
    }

    [Fact]
    public void ComputeDisplaySize_fits_viewport_at_1x_and_scales_at_zoom()
    {
        // Portrait page (1.5 aspect) inside wide 400x450 viewport is height-constrained (300x450)
        var fit = PdfReaderState.ComputeDisplaySize(400, 450, 1.5, 1.0);
        Assert.Equal(300.0, fit.Width);
        Assert.Equal(450.0, fit.Height);

        var zoomed = PdfReaderState.ComputeDisplaySize(400, 450, 1.5, 2.0);
        Assert.Equal(600.0, zoomed.Width);
        Assert.Equal(900.0, zoomed.Height);

        // Portrait page (1.5 aspect) inside narrow 300x600 viewport is width-constrained (300x450)
        var narrow = PdfReaderState.ComputeDisplaySize(300, 600, 1.5, 1.0);
        Assert.Equal(300.0, narrow.Width);
        Assert.Equal(450.0, narrow.Height);

        // Zero viewport yields zero
        Assert.Equal(new PdfDisplaySize(0, 0), PdfReaderState.ComputeDisplaySize(0, 600, 1.5, 1.0));
    }

    [Fact]
    public void PageCache_evicts_least_recently_used_beyond_capacity()
    {
        var cache = new PdfPageCache<int>(capacity: 3);
        cache.Set("a", 1);
        cache.Set("b", 2);
        cache.Set("c", 3);

        // Touch "a" so "b" becomes least recently used
        Assert.True(cache.TryGet("a", out var aVal));
        Assert.Equal(1, aVal);

        cache.Set("d", 4);

        Assert.Equal(3, cache.Count);
        Assert.False(cache.TryGet("b", out _));
        Assert.True(cache.TryGet("a", out _));
        Assert.True(cache.TryGet("c", out _));
        Assert.True(cache.TryGet("d", out _));

        cache.Clear();
        Assert.Equal(0, cache.Count);
    }
}
