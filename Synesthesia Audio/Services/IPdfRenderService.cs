namespace Synesthesia_Audio.Services;

public sealed record PdfPageImage(
    byte[] PngBytes,
    int PageIndex,
    int PageCount,
    int Width = 0,
    int Height = 0);

/// <summary>
/// Platform-native in-app PDF page rasterizer (Windows.Data.Pdf on Windows, Android.Graphics.Pdf.PdfRenderer on Android).
/// </summary>
public interface IPdfRenderService
{
    bool IsSupported { get; }
    Task<int> GetPageCountAsync(string localPdfPath, CancellationToken cancellationToken = default);
    Task<PdfPageImage?> RenderPageAsync(string localPdfPath, int pageIndex, int targetWidthPx = 1200, CancellationToken cancellationToken = default);
}
