namespace Synesthesia_Audio.Styles;

/// <summary>
/// Shared so the sidebar, preview pane and page grids all switch between phone and desktop layouts at the same width.
/// </summary>
public static class AppBreakpoints
{
    public const double Wide = 1000;

    public const double SidebarWidth = 248;
    public const double PreviewPaneWidth = 336;
    public const double AlbumMetaWidth = 368;
    public const double PlaylistRailWidth = 280;
    public const double TransportDockHeight = 76;
    public const double SettingsRailWidth = 224;

    // Caps line length so text stays readable on wide windows.
    public const double ReaderMaxWidth = 820;

    public static bool IsWide(double width) => width >= Wide;
}
