using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

/// <summary>A failed listing must never wipe the library cache, so the fake source can throw on demand.</summary>
public sealed class ScanListingTests
{
    private sealed class FakeFileSource : IScanFileSource
    {
        public Dictionary<string, List<ScanEntry>> Directories { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ThrowFor { get; } = new(StringComparer.OrdinalIgnoreCase);

        public FakeFileSource WithDirectory(string path, params ScanEntry[] entries)
        {
            Directories[path] = entries.ToList();
            return this;
        }

        public Task<IReadOnlyList<ScanEntry>> ListAsync(string path, CancellationToken cancellationToken = default)
        {
            if (ThrowFor.Contains(path)) throw new IOException($"cannot list {path}");
            return Task.FromResult<IReadOnlyList<ScanEntry>>(
                Directories.TryGetValue(path, out var entries) ? entries : new List<ScanEntry>());
        }
    }

    private static bool IsAudio(string path) =>
        path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".flac", StringComparison.OrdinalIgnoreCase);

    private static bool IsSystem(string path) =>
        path.Contains("__MACOSX", StringComparison.OrdinalIgnoreCase) ||
        System.IO.Path.GetFileName(path).StartsWith("._", StringComparison.Ordinal);

    [Fact]
    public async Task Root_failure_is_reported_and_forbids_replacing_the_cache()
    {
        var source = new FakeFileSource();
        source.ThrowFor.Add("/music");

        var listing = await ScanListing.CollectAudioFilesAsync(source, "/music", IsAudio, IsSystem);

        Assert.True(listing.RootFailed);
        Assert.Empty(listing.AudioFiles);
        Assert.False(LibraryCacheMergePolicy.CanReplaceWholeCache(listing));
    }

    [Fact]
    public async Task Complete_walk_allows_replacing_the_cache()
    {
        var source = new FakeFileSource()
            .WithDirectory("/music", new ScanEntry("/music/RJ000001", true))
            .WithDirectory("/music/RJ000001", new ScanEntry("/music/RJ000001/01.mp3", false));

        var listing = await ScanListing.CollectAudioFilesAsync(source, "/music", IsAudio, IsSystem);

        Assert.False(listing.RootFailed);
        Assert.True(listing.IsComplete);
        Assert.True(LibraryCacheMergePolicy.CanReplaceWholeCache(listing));
        Assert.Single(listing.AudioFiles);
    }

    [Fact]
    public async Task Works_under_a_failed_subfolder_are_retained()
    {
        var source = new FakeFileSource()
            .WithDirectory("/music",
                new ScanEntry("/music/RJ000001", true),
                new ScanEntry("/music/RJ000002", true),
                new ScanEntry("/music/RJ000003", true))
            .WithDirectory("/music/RJ000001", new ScanEntry("/music/RJ000001/01.mp3", false));
        source.ThrowFor.Add("/music/RJ000002");
        // RJ000003 lists fine but is empty: that work really is gone and should be dropped.

        var listing = await ScanListing.CollectAudioFilesAsync(source, "/music", IsAudio, IsSystem);

        Assert.False(listing.IsComplete);
        Assert.False(LibraryCacheMergePolicy.CanReplaceWholeCache(listing));

        var scanned = new[] { "/music/RJ000001" };
        var cached = new[] { "/music/RJ000001", "/music/RJ000002", "/music/RJ000003" };

        var merged = LibraryCacheMergePolicy.Merge(scanned, cached, listing.FailedPaths, path => path);

        Assert.Contains("/music/RJ000001", merged);
        Assert.Contains("/music/RJ000002", merged); // kept: its folder could not be read
        Assert.DoesNotContain("/music/RJ000003", merged); // dropped: listed successfully and is gone
    }

    [Fact]
    public void Merge_without_failures_is_just_the_scanned_list()
    {
        var merged = LibraryCacheMergePolicy.Merge(
            new[] { "/music/A" },
            new[] { "/music/old" },
            Array.Empty<string>(),
            path => path);

        Assert.Equal(new[] { "/music/A" }, merged);
    }

    [Fact]
    public async Task System_files_and_system_folders_are_skipped()
    {
        var source = new FakeFileSource()
            .WithDirectory("/music",
                new ScanEntry("/music/__MACOSX", true),
                new ScanEntry("/music/RJ000001", true),
                new ScanEntry("/music/._01.mp3", false))
            .WithDirectory("/music/RJ000001", new ScanEntry("/music/RJ000001/01.mp3", false));

        var listing = await ScanListing.CollectAudioFilesAsync(source, "/music", IsAudio, IsSystem);

        Assert.Single(listing.AudioFiles);
        Assert.Equal("/music/RJ000001/01.mp3", listing.AudioFiles[0]);
    }

    [Fact]
    public async Task Trailing_slash_on_the_root_is_tolerated()
    {
        var source = new FakeFileSource()
            .WithDirectory("/music/", new ScanEntry("/music/RJ000001/01.mp3", false));

        var listing = await ScanListing.CollectAudioFilesAsync(source, "/music/", IsAudio, IsSystem);

        Assert.Single(listing.AudioFiles);
        Assert.Empty(listing.FailedPaths);
    }

    [Fact]
    public void Path_containment_handles_both_separators()
    {
        Assert.True(ScanListing.IsUnderOrEqual(@"C:\Music\A\01.mp3", @"C:\Music\A"));
        Assert.True(ScanListing.IsUnderOrEqual("C:/Music/A/01.mp3", @"C:\Music\A"));
        Assert.True(ScanListing.IsUnderOrEqual(@"C:\Music\A", @"C:\Music\A"));
        Assert.False(ScanListing.IsUnderOrEqual(@"C:\Music\AB\01.mp3", @"C:\Music\A"));
    }

    [Fact]
    public async Task Collects_extra_files_alongside_audio_and_skips_system_files()
    {
        var source = new FakeFileSource()
            .WithDirectory("/music",
                new ScanEntry("/music/RJ000001", true),
                new ScanEntry("/music/__MACOSX", true))
            .WithDirectory("/music/RJ000001",
                new ScanEntry("/music/RJ000001/01.mp3", false),
                new ScanEntry("/music/RJ000001/01.lrc", false),
                new ScanEntry("/music/RJ000001/booklet.pdf", false),
                new ScanEntry("/music/RJ000001/Bonus", true),
                new ScanEntry("/music/RJ000001/._art.png", false))
            .WithDirectory("/music/RJ000001/Bonus",
                new ScanEntry("/music/RJ000001/Bonus/art_01.png", false),
                new ScanEntry("/music/RJ000001/Bonus/synesthesia.json", false))
            .WithDirectory("/music/__MACOSX",
                new ScanEntry("/music/__MACOSX/ignored.txt", false));

        var listing = await ScanListing.CollectAudioFilesAsync(
            source,
            "/music",
            IsAudio,
            IsSystem,
            isExtraFile: path => ExtrasClassifier.Classify(path) != ExtraFileKind.None);

        Assert.Equal(new[] { "/music/RJ000001/01.mp3" }, listing.AudioFiles);
        Assert.Equal(
            new[]
            {
                "/music/RJ000001/01.lrc",
                "/music/RJ000001/Bonus/art_01.png",
                "/music/RJ000001/booklet.pdf"
            },
            listing.ExtraFiles.OrderBy(p => p, StringComparer.Ordinal));
    }

    [Fact]
    public void AssignFilesToWorks_attaches_extras_to_deepest_work_and_ignores_strays()
    {
        var works = new[]
        {
            "/music/RJ000001",
            "/music/RJ000001/NestedWork",
            "/music/RJ000002"
        };

        var extras = new[]
        {
            "/music/README.txt",
            "/music/RJ000001/page10.png",
            "/music/RJ000001/page2.png",
            "/music/RJ000001/Subtitles/01.srt",
            "/music/RJ000001/NestedWork/script.txt",
            "/music/RJ000002/booklet.pdf"
        };

        var assigned = ScanListing.AssignFilesToWorks(extras, works);

        Assert.Equal(3, assigned.Count);
        Assert.Equal(
            new[]
            {
                "/music/RJ000001/page2.png",
                "/music/RJ000001/page10.png",
                "/music/RJ000001/Subtitles/01.srt"
            },
            assigned["/music/RJ000001"]);
        Assert.Equal(new[] { "/music/RJ000001/NestedWork/script.txt" }, assigned["/music/RJ000001/NestedWork"]);
        Assert.Equal(new[] { "/music/RJ000002/booklet.pdf" }, assigned["/music/RJ000002"]);
    }
}
