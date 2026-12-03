using System.Text;

namespace Synesthesia_Audio.Services.Logging;

public class LogService
{
    private const int DefaultTailLines = 500;
    private const int TailChunkBytes = 256 * 1024;

    public string GetLogFilePath()
    {
        return Path.Combine(FileSystem.AppDataDirectory, "logs", "app.log");
    }

    public async Task<string> ReadTailAsync(int lineCount = DefaultTailLines)
    {
        var logDir = Path.Combine(FileSystem.AppDataDirectory, "logs");
        if (!Directory.Exists(logDir))
            return "No logs recorded yet.";

        // GetSortedLogFiles returns newest-first (app.log, app.1.log, app.2.log, ...).
        // Walk newest-first, prepending each older file's tail so the output remains chronological.
        var files = GetSortedLogFiles(logDir);
        var collected = new List<string>(lineCount);

        foreach (var file in files)
        {
            if (collected.Count >= lineCount) break;

            try
            {
                var chunk = await ReadTailChunkAsync(file, lineCount - collected.Count).ConfigureAwait(false);
                if (chunk.Count > 0) collected.InsertRange(0, chunk);
            }
            catch (IOException)
            {
                // A log currently rotating: skip it rather than fail the whole view.
            }
        }

        return collected.Count == 0
            ? "No logs recorded yet."
            : string.Join(Environment.NewLine, collected).TrimEnd();
    }

    private static async Task<IReadOnlyList<string>> ReadTailChunkAsync(string path, int maxLines)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        var length = stream.Length;
        var bytesToRead = (int)Math.Min(length, TailChunkBytes);
        var startedMidFile = bytesToRead < length;

        if (bytesToRead <= 0) return Array.Empty<string>();

        stream.Seek(length - bytesToRead, SeekOrigin.Begin);

        var buffer = new byte[bytesToRead];
        int totalRead = 0;
        while (totalRead < bytesToRead)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(totalRead, bytesToRead - totalRead)).ConfigureAwait(false);
            if (read == 0) break;
            totalRead += read;
        }

        var text = Encoding.UTF8.GetString(buffer, 0, totalRead);
        return Synesthesia_Audio.Core.LogTail.LastLines(text, maxLines, dropPartialFirstLine: startedMidFile);
    }

    public async Task<string> ReadAllLogsAsync()
    {
        var logDir = Path.Combine(FileSystem.AppDataDirectory, "logs");
        if (!Directory.Exists(logDir))
            return "No logs recorded yet.";

        var sb = new StringBuilder();
        // Reverse newest-first -> oldest-first so full log export reads chronologically from top to bottom.
        var files = GetSortedLogFiles(logDir).Reverse();

        foreach (var file in files)
        {
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                var content = await reader.ReadToEndAsync().ConfigureAwait(false);

                if (sb.Length > 0) sb.AppendLine();
                sb.AppendLine($"--- {Path.GetFileName(file)} ({new FileInfo(file).LastWriteTime:yyyy-MM-dd HH:mm}) ---");
                sb.Append(content);
            }
            catch (IOException)
            {
            }
        }

        return sb.Length == 0 ? "No logs recorded yet." : sb.ToString();
    }

    public async Task CopyLogsToClipboardAsync()
    {
        var content = await ReadAllLogsAsync();
        await Clipboard.Default.SetTextAsync(content);
    }

    public async Task OpenLogFileAsync()
    {
        var path = GetLogFilePath();
        if (File.Exists(path))
        {
            await Launcher.Default.OpenAsync(new OpenFileRequest("Application Logs", new ReadOnlyFile(path)));
        }
    }

    public string GetLogSummary()
    {
        var logDir = Path.Combine(FileSystem.AppDataDirectory, "logs");
        if (!Directory.Exists(logDir)) return "No logs";

        var files = Directory.GetFiles(logDir, "app*.log");
        long totalBytes = 0;
        int totalLines = 0;
        foreach (var f in files)
        {
            try
            {
                totalBytes += new FileInfo(f).Length;
                using var stream = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                while (reader.ReadLine() != null) totalLines++;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"LogService: could not inspect {f}: {ex.Message}");
            }
        }

        var sizeText = totalBytes < 1024 * 1024
            ? $"{totalBytes / 1024} KB"
            : $"{totalBytes / (1024 * 1024.0):F1} MB";

        return $"{files.Length} file(s) · {sizeText} · {totalLines:N0} lines · {FileLogWriter.RetentionDays}d retention";
    }

    private static string[] GetSortedLogFiles(string logDir)
    {
        var files = Directory.GetFiles(logDir, "app*.log");
        Array.Sort(files, (a, b) =>
        {
            var aNum = ExtractNumber(Path.GetFileNameWithoutExtension(a));
            var bNum = ExtractNumber(Path.GetFileNameWithoutExtension(b));
            return aNum.CompareTo(bNum);
        });
        return files;
    }

    private static int ExtractNumber(string name)
    {
        if (name == "app") return 0;
        var numPart = name.Replace("app.", "");
        return int.TryParse(numPart, out var n) ? n : 999;
    }
}
