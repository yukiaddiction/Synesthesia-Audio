namespace Synesthesia_Audio.Services;

public sealed class DefaultPdfRenderService : IPdfRenderService
{
    public bool IsSupported => false;

    public Task<int> GetPageCountAsync(string localPdfPath, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<PdfPageImage?> RenderPageAsync(string localPdfPath, int pageIndex, int targetWidthPx = 1200, CancellationToken cancellationToken = default) =>
        Task.FromResult<PdfPageImage?>(null);
}
