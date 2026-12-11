#if ANDROID
using Android.Graphics;
using Android.Graphics.Pdf;
using Android.OS;
using Microsoft.Extensions.Logging;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Renders PDF booklet pages to PNG bytes in-app using Android.Graphics.Pdf.PdfRenderer (API 21+).
/// </summary>
public sealed class AndroidPdfRenderService : IPdfRenderService
{
    private readonly ILogger<AndroidPdfRenderService> _logger;
    private readonly SemaphoreSlim _renderGate = new(1, 1);

    public AndroidPdfRenderService(ILogger<AndroidPdfRenderService> logger) => _logger = logger;

    public bool IsSupported => true;

    public async Task<int> GetPageCountAsync(string localPdfPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(localPdfPath) || !File.Exists(localPdfPath)) return 0;

        await _renderGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                using var fd = ParcelFileDescriptor.Open(new Java.IO.File(localPdfPath), ParcelFileMode.ReadOnly);
                if (fd == null) return 0;
                using var renderer = new PdfRenderer(fd);
                return renderer.PageCount;
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Android PDF page count failed");
            return 0;
        }
        finally
        {
            _renderGate.Release();
        }
    }

    public async Task<PdfPageImage?> RenderPageAsync(string localPdfPath, int pageIndex, int targetWidthPx = 1200, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(localPdfPath) || !File.Exists(localPdfPath) || pageIndex < 0) return null;

        await _renderGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var fd = ParcelFileDescriptor.Open(new Java.IO.File(localPdfPath), ParcelFileMode.ReadOnly);
                if (fd == null) return null;
                using var renderer = new PdfRenderer(fd);
                var count = renderer.PageCount;
                if (pageIndex >= count) return null;

                using var page = renderer.OpenPage(pageIndex);
                var width = Math.Clamp(targetWidthPx, 400, 2400);
                var aspect = page.Width > 0 ? (double)page.Height / page.Width : 1.414;
                var height = Math.Max(1, (int)Math.Round(width * aspect));

                using var bitmap = Bitmap.CreateBitmap(width, height, Bitmap.Config.Argb8888!);
                if (bitmap == null) return null;

                // PDF pages often have transparent backgrounds; paint white first for legible dark ink.
                using (var canvas = new Canvas(bitmap))
                {
                    canvas.DrawColor(global::Android.Graphics.Color.White);
                }

                page.Render(bitmap, null, null, PdfRenderMode.ForDisplay);

                using var ms = new MemoryStream();
                bitmap.Compress(Bitmap.CompressFormat.Png!, 90, ms);
                return new PdfPageImage(ms.ToArray(), pageIndex, count, width, height);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (System.OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Android PDF page render failed (page {Page})", pageIndex);
            return null;
        }
        finally
        {
            _renderGate.Release();
        }
    }
}
#endif
