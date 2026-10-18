using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using RoboCopyGui.Models;

namespace RoboCopyGui.Services;

public class RobocopyEngine
{
    private static readonly Regex SummaryDirsRegex = new(@"Dirs\s*:\s*(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SummaryFilesRegex = new(@"Files\s*:\s*(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SummaryBytesRegex = new(@"Bytes\s*:\s*([^\s]+)\s+([^\s]+)\s+([^\s]+)\s+([^\s]+)\s+([^\s]+)\s+([^\s]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SummarySpeedRegex = new(@"Speed\s*:\s*([^\r\n]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SummaryTimeRegex = new(@"Times\s*:\s*([^\r\n]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public event Action<string>? OutputReceived;

    public List<string> BuildArguments(BackupTask task, bool isDryRun)
    {
        var args = new List<string>();

        // Source and Target (quoted)
        args.Add($"\"{task.Source.TrimEnd('\\')}\"");
        args.Add($"\"{task.Target.TrimEnd('\\')}\"");

        // Copy flags
        if (task.CopySubdirectoriesIncludingEmpty)
        {
            if (task.DeleteExtraItems)
            {
                // /MIR is equivalent to /E plus /PURGE
                args.Add("/MIR");
            }
            else
            {
                args.Add("/E");
            }
        }
        else if (task.DeleteExtraItems)
        {
            args.Add("/PURGE");
        }

        if (task.OverwriteNewerFiles)
        {
            // By default robocopy skips older/same files. /IS includes same files, /IT includes tweaked
            args.Add("/IS");
        }

        if (task.FatFileTimes)
        {
            args.Add("/FFT");
        }

        if (task.WaitForShareHeader)
        {
            args.Add("/TBD");
        }

        if (task.MultiThreadedCount > 1)
        {
            args.Add($"/MT:{task.MultiThreadedCount}");
        }

        args.Add($"/R:{task.RetryCount}");
        args.Add($"/W:{task.WaitPerRetrySeconds}");

        if (task.NoProgress)
        {
            args.Add("/NP");
        }

        if (task.NoDirectoryListings)
        {
            args.Add("/NDL");
        }

        if (task.UseVolumeShadowCopy)
        {
            args.Add("/B"); // Backup mode (often used with VSS / administrative rights)
        }

        if (task.UnbufferedIo)
        {
            args.Add("/J"); // Unbuffered I/O for large files
        }

        // Excluded directories /XD
        if (task.ExcludedDirectories.Count > 0)
        {
            args.Add("/XD");
            foreach (var xd in task.ExcludedDirectories)
            {
                if (!string.IsNullOrWhiteSpace(xd))
                {
                    args.Add(xd.Contains(' ') ? $"\"{xd}\"" : xd);
                }
            }
        }

        // Excluded files /XF
        if (task.ExcludedFiles.Count > 0)
        {
            args.Add("/XF");
            foreach (var xf in task.ExcludedFiles)
            {
                if (!string.IsNullOrWhiteSpace(xf))
                {
                    args.Add(xf.Contains(' ') ? $"\"{xf}\"" : xf);
                }
            }
        }

        // Dry run /L
        if (isDryRun)
        {
            args.Add("/L");
        }

        // Custom switches (clean up any legacy /unilog or /tee that user might have in custom string)
        if (!string.IsNullOrWhiteSpace(task.CustomRobocopySwitches))
        {
            var parts = SplitCommandLineArguments(task.CustomRobocopySwitches);
            foreach (var part in parts)
            {
                // Filter out any hardcoded unilog or tee since we manage logging reliably via Process stdout/file
                if (part.StartsWith("/unilog", StringComparison.OrdinalIgnoreCase) ||
                    part.StartsWith("/log", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("/tee", StringComparison.OrdinalIgnoreCase) ||
                    (isDryRun && part.Equals("/L", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
                args.Add(part);
            }
        }

        return args;
    }

    public async Task<RobocopySummary> ExecuteAsync(
        BackupTask task, 
        bool isDryRun, 
        string? resolvedLogPath = null, 
        string? defaultLogDir = null,
        CancellationToken cancellationToken = default)
    {
        var summary = new RobocopySummary();
        var argumentsList = BuildArguments(task, isDryRun);

        // Determine log path - always use native /UNILOG so Robocopy writes genuine UTF-16 Unicode without /TEE performance loss
        string effectiveLogPath = resolvedLogPath ?? string.Empty;
        if (string.IsNullOrWhiteSpace(effectiveLogPath))
        {
            var logsDir = !string.IsNullOrWhiteSpace(defaultLogDir) 
                ? defaultLogDir 
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RoboCopyGui", "logs");
            if (!Directory.Exists(logsDir)) Directory.CreateDirectory(logsDir);
            var safeName = string.Join("_", task.Name.Split(Path.GetInvalidFileNameChars()));
            if (string.IsNullOrWhiteSpace(safeName)) safeName = task.Id.ToString();
            effectiveLogPath = Path.Combine(logsDir, $"{safeName}.log");
        }

        var dir = Path.GetDirectoryName(effectiveLogPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        // Pre-validate source directory
        if (!Directory.Exists(task.Source))
        {
            throw new DirectoryNotFoundException($"Source directory does not exist or is not reachable:\n{task.Source}");
        }

        // Pre-validate target parent directory / path accessibility
        var targetRoot = Path.GetPathRoot(task.Target);
        if (!string.IsNullOrEmpty(targetRoot) && !Directory.Exists(targetRoot))
        {
            throw new DirectoryNotFoundException($"Target drive or network share is not reachable or disconnected:\n{targetRoot}");
        }

        argumentsList.Add($"/UNILOG:\"{effectiveLogPath}\"");
        var arguments = string.Join(" ", argumentsList);

        OutputReceived?.Invoke($"[Robocopy] Starting: robocopy {arguments}");

        var psi = new ProcessStartInfo
        {
            FileName = "robocopy.exe",
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = psi };

        // Non-blocking throttled progress monitor (reads UNILOG every 500ms via non-locking read-only stream)
        using var progressCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var progressMonitorTask = Task.Run(async () =>
        {
            long lastBytePos = 0;
            string lastActiveItem = string.Empty;
            int scannedFiles = 0;

            while (!progressCts.Token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(500, progressCts.Token);

                    if (File.Exists(effectiveLogPath))
                    {
                        using var fs = new FileStream(effectiveLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        if (fs.Length > lastBytePos)
                        {
                            fs.Seek(lastBytePos, SeekOrigin.Begin);
                            using var reader = new StreamReader(fs, Encoding.Unicode, detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: true);
                            string? l;
                            while ((l = reader.ReadLine()) != null)
                            {
                                var trim = l.Trim();
                                if (trim.StartsWith("New File", StringComparison.OrdinalIgnoreCase) ||
                                    trim.StartsWith("Newer", StringComparison.OrdinalIgnoreCase) ||
                                    trim.StartsWith("Older", StringComparison.OrdinalIgnoreCase) ||
                                    trim.StartsWith("Changed", StringComparison.OrdinalIgnoreCase) ||
                                    trim.StartsWith("*EXTRA File", StringComparison.OrdinalIgnoreCase))
                                {
                                    scannedFiles++;
                                    lastActiveItem = trim;
                                }
                            }
                            lastBytePos = fs.Position;

                            if (!string.IsNullOrEmpty(lastActiveItem))
                            {
                                OutputReceived?.Invoke($"[Progress] {scannedFiles} items processed... Active: {lastActiveItem}");
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { break; }
                catch { /* Ignore brief access conflicts during robocopy flush */ }
            }
        }, progressCts.Token);

        try
        {
            process.Start();
            await process.WaitForExitAsync(cancellationToken);
            summary.ExitCode = process.ExitCode;
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
            catch { }
            throw;
        }
        finally
        {
            progressCts.Cancel();
            try { await progressMonitorTask; } catch { }
        }

        // Wait a brief moment to ensure robocopy process flushed final summary and closed file handles
        await Task.Delay(200, cancellationToken);

        // Read log file produced natively by robocopy in genuine UTF-16 Unicode
        if (File.Exists(effectiveLogPath))
        {
            try
            {
                using var readStream = new FileStream(effectiveLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var streamReader = new StreamReader(readStream, Encoding.Unicode);
                var allLines = new List<string>();
                string? line;
                string currentDirectory = string.Empty;

                while ((line = await streamReader.ReadLineAsync(cancellationToken)) != null)
                {
                    allLines.Add(line);
                    ParseLineForChanges(line, ref currentDirectory, summary);
                }

                ParseSummaryStats(allLines, summary);

                OutputReceived?.Invoke($"[Robocopy] Finished. Processed {summary.Changes.Count} changed items. Exit code: {summary.ExitCode} ({summary.ExitCodeMessage})");
            }
            catch (Exception ex)
            {
                OutputReceived?.Invoke($"[Warning] Failed to read log file: {ex.Message}");
            }
        }

        return summary;
    }

    private static void ParseLineForChanges(string line, ref string currentDirectory, RobocopySummary summary)
    {
        if (string.IsNullOrWhiteSpace(line)) return;

        var trimmed = line.Trim();

        // Check if line indicates current Directory
        // E.g.: "   New Dir          D:\Documents Drive\Test\"
        // or standard robocopy directory indicator
        if (trimmed.StartsWith("*EXTRA Dir", StringComparison.OrdinalIgnoreCase))
        {
            var dirPath = ExtractTrailingPath(trimmed, "*EXTRA Dir");
            summary.Changes.Add(new RobocopyChangeItem
            {
                Type = ChangeType.ExtraDirectory,
                Path = dirPath,
                Description = "Deleted (Extra Directory)"
            });
            return;
        }

        if (trimmed.StartsWith("New Dir", StringComparison.OrdinalIgnoreCase))
        {
            var dirPath = ExtractTrailingPath(trimmed, "New Dir");
            currentDirectory = dirPath;
            summary.Changes.Add(new RobocopyChangeItem
            {
                Type = ChangeType.NewDirectory,
                Path = dirPath,
                Description = "Created (New Directory)"
            });
            return;
        }

        // Standard directory header in robocopy:
        // "                           D:\Documents Drive\folder\"
        if (trimmed.EndsWith("\\") && (trimmed.Contains(":\\") || trimmed.StartsWith("\\\\")))
        {
            currentDirectory = trimmed;
            return;
        }

        // Extra file
        if (trimmed.StartsWith("*EXTRA File", StringComparison.OrdinalIgnoreCase))
        {
            var file = ExtractTrailingPath(trimmed, "*EXTRA File");
            summary.Changes.Add(new RobocopyChangeItem
            {
                Type = ChangeType.ExtraFile,
                Path = CombinePath(currentDirectory, file),
                Description = "Deleted (Extra File)"
            });
            return;
        }

        // New File
        if (trimmed.StartsWith("New File", StringComparison.OrdinalIgnoreCase))
        {
            var file = ExtractTrailingPath(trimmed, "New File");
            summary.Changes.Add(new RobocopyChangeItem
            {
                Type = ChangeType.NewFile,
                Path = CombinePath(currentDirectory, file),
                Description = "Copied (New File)"
            });
            return;
        }

        // Newer
        if (trimmed.StartsWith("Newer", StringComparison.OrdinalIgnoreCase))
        {
            var file = ExtractTrailingPath(trimmed, "Newer");
            summary.Changes.Add(new RobocopyChangeItem
            {
                Type = ChangeType.NewerFile,
                Path = CombinePath(currentDirectory, file),
                Description = "Replaced (Source Newer)"
            });
            return;
        }

        // Older
        if (trimmed.StartsWith("Older", StringComparison.OrdinalIgnoreCase))
        {
            var file = ExtractTrailingPath(trimmed, "Older");
            summary.Changes.Add(new RobocopyChangeItem
            {
                Type = ChangeType.OlderFile,
                Path = CombinePath(currentDirectory, file),
                Description = "Replaced (Source Older)"
            });
            return;
        }

        // Changed
        if (trimmed.StartsWith("Changed", StringComparison.OrdinalIgnoreCase))
        {
            var file = ExtractTrailingPath(trimmed, "Changed");
            summary.Changes.Add(new RobocopyChangeItem
            {
                Type = ChangeType.ChangedFile,
                Path = CombinePath(currentDirectory, file),
                Description = "Replaced (Size/Attr Changed)"
            });
            return;
        }
    }

    private static string ExtractTrailingPath(string line, string prefix)
    {
        var rest = line[prefix.Length..].Trim();
        // Robocopy often outputs file size before the file/folder name:
        // E.g. "       12.3 m   filename.txt"
        // E.g. "       26523   Folder.jpg"
        // E.g. for directories: "          -1   C:\path\to\dir\"
        // Strip any leading size token (including negative sizes like -1 or sizes with unit suffixes k/m/g/t)
        var match = Regex.Match(rest, @"^\s*-?[\d\.]+\s*(?:[kKmMgGtT]b?)?\s+(.*)$");
        if (match.Success)
        {
            return match.Groups[1].Value.Trim();
        }
        return rest;
    }

    private static string CombinePath(string dir, string file)
    {
        if (string.IsNullOrEmpty(dir)) return file;
        return Path.Combine(dir, file);
    }

    private static void ParseSummaryStats(List<string> lines, RobocopySummary summary)
    {
        foreach (var line in lines)
        {
            var dirsMatch = SummaryDirsRegex.Match(line);
            if (dirsMatch.Success)
            {
                summary.DirsTotal = int.Parse(dirsMatch.Groups[1].Value);
                summary.DirsCopied = int.Parse(dirsMatch.Groups[2].Value);
                summary.DirsSkipped = int.Parse(dirsMatch.Groups[3].Value);
                summary.DirsMismatch = int.Parse(dirsMatch.Groups[4].Value);
                summary.DirsFailed = int.Parse(dirsMatch.Groups[5].Value);
                summary.DirsExtra = int.Parse(dirsMatch.Groups[6].Value);
                continue;
            }

            var filesMatch = SummaryFilesRegex.Match(line);
            if (filesMatch.Success)
            {
                summary.FilesTotal = int.Parse(filesMatch.Groups[1].Value);
                summary.FilesCopied = int.Parse(filesMatch.Groups[2].Value);
                summary.FilesSkipped = int.Parse(filesMatch.Groups[3].Value);
                summary.FilesMismatch = int.Parse(filesMatch.Groups[4].Value);
                summary.FilesFailed = int.Parse(filesMatch.Groups[5].Value);
                summary.FilesExtra = int.Parse(filesMatch.Groups[6].Value);
                continue;
            }

            if (line.TrimStart().StartsWith("Bytes :", StringComparison.OrdinalIgnoreCase))
            {
                // Typical line: "   Bytes :   50.74 m         0   50.74 m         0         0   6.470 g"
                // Or: "   Bytes :   1024         0      1024         0         0         0"
                // Columns: Total, Copied, Skipped, Mismatch, Failed, Extras
                var content = line[(line.IndexOf("Bytes :", StringComparison.OrdinalIgnoreCase) + 7)..].Trim();
                var rawTokens = content.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                var values = new List<string>();

                for (int i = 0; i < rawTokens.Length; i++)
                {
                    var token = rawTokens[i];
                    // If the next token is a unit letter (k, m, g, t, b) without numbers, combine it
                    if (i + 1 < rawTokens.Length && Regex.IsMatch(rawTokens[i + 1], @"^[kmgtKMGT]b?$", RegexOptions.IgnoreCase))
                    {
                        values.Add($"{token} {rawTokens[i + 1].ToUpperInvariant()}B");
                        i++; // skip unit token
                    }
                    else
                    {
                        values.Add(token);
                    }
                }

                if (values.Count >= 2)
                {
                    summary.BytesCopiedFormatted = values[1];
                }
                if (values.Count >= 6)
                {
                    summary.BytesExtraFormatted = values[5];
                }
                continue;
            }

            var speedMatch = SummarySpeedRegex.Match(line);
            if (speedMatch.Success)
            {
                summary.SpeedFormatted = speedMatch.Groups[1].Value.Trim();
                continue;
            }

            var timeMatch = SummaryTimeRegex.Match(line);
            if (timeMatch.Success)
            {
                summary.TotalTimeFormatted = timeMatch.Groups[1].Value.Trim();
                continue;
            }
        }
    }

    private static List<string> SplitCommandLineArguments(string commandLine)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(commandLine)) return result;

        var inQuote = false;
        var current = new StringBuilder();

        for (int i = 0; i < commandLine.Length; i++)
        {
            char c = commandLine[i];
            if (c == '"')
            {
                inQuote = !inQuote;
            }
            else if (char.IsWhiteSpace(c) && !inQuote)
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
            }
            else
            {
                current.Append(c);
            }
        }

        if (current.Length > 0)
        {
            result.Add(current.ToString());
        }

        return result;
    }
}
