#if WINDOWS
using Microsoft.Extensions.Logging;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Synesthesia_Audio.Services;

/// <summary>
/// Renders PDF booklet pages to PNG bytes in-app using Windows.Data.Pdf.PdfDocument.
/// </summary>
public sealed class WindowsPdfRenderService : IPdfRenderService
{
    private readonly ILogger<WindowsPdfRenderService> _logger;

    public WindowsPdfRenderService(ILogger<WindowsPdfRenderService> logger) => _logger = logger;

    public bool IsSupported => true;

    public async Task<int> GetPageCountAsync(string localPdfPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(localPdfPath) || !File.Exists(localPdfPath)) return 0;
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(localPdfPath));
            var doc = await PdfDocument.LoadFromFileAsync(file);
            return (int)doc.PageCount;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Windows PDF page count failed");
            return 0;
        }
    }

    public async Task<PdfPageImage?> RenderPageAsync(string localPdfPath, int pageIndex, int targetWidthPx = 1200, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(localPdfPath) || !File.Exists(localPdfPath) || pageIndex < 0) return null;

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(localPdfPath));
            var doc = await PdfDocument.LoadFromFileAsync(file);
            if (pageIndex >= (int)doc.PageCount) return null;

            cancellationToken.ThrowIfCancellationRequested();

            using var page = doc.GetPage((uint)pageIndex);
            using var randomStream = new InMemoryRandomAccessStream();
            var width = Math.Clamp(targetWidthPx, 400, 3200);
            var aspect = page.Size.Width > 0 ? page.Size.Height / page.Size.Width : 1.414;
            var height = Math.Max(1, (int)Math.Round(width * aspect));
            var options = new PdfPageRenderOptions
            {
                DestinationWidth = (uint)width,
                BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255)
            };

            await page.RenderToStreamAsync(randomStream, options);
            randomStream.Seek(0);

            using var netStream = randomStream.AsStreamForRead();
            using var ms = new MemoryStream();
            await netStream.CopyToAsync(ms, cancellationToken).ConfigureAwait(false);
            return new PdfPageImage(ms.ToArray(), pageIndex, (int)doc.PageCount, width, height);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Windows PDF page render failed (page {Page})", pageIndex);
            return null;
        }
    }
}
#endif
