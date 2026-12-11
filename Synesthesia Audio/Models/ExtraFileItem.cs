using CommunityToolkit.Mvvm.ComponentModel;
using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Models;

public sealed partial class ExtraFileItem : ObservableObject
{
    public string FilePath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string RelativePath { get; init; } = string.Empty;
    public ExtraFileKind Kind { get; init; }
    public bool IsCloud { get; init; }
    public bool IsNsfw { get; init; }

    /// <summary>Resolved local file path once downloaded (for cloud items) or the original path (for local items).</summary>
    [ObservableProperty]
    private string _localPath = string.Empty;

    public string BadgeText => Kind switch
    {
        ExtraFileKind.Image => Path.GetExtension(FileName).TrimStart('.').ToUpperInvariant(),
        ExtraFileKind.Pdf => "PDF",
        ExtraFileKind.Text => Path.GetExtension(FileName).TrimStart('.').ToUpperInvariant(),
        _ => string.Empty
    };
}
