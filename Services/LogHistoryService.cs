using System.IO;
using System.Text;
using RoboCopyGui.Models;

namespace RoboCopyGui.Services;

public static class LogHistoryService
{
    public static string GetLogsRootDirectory(string? defaultLogDir)
    {
        return !string.IsNullOrWhiteSpace(defaultLogDir)
            ? defaultLogDir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RoboCopyGui", "logs");
    }

    /// <summary>
    /// Converts a task name into a lowercase, Linux-friendly slug without spaces.
    /// </summary>
    public static string ToLinuxSlug(string? taskName, Guid fallbackId)
    {
        if (string.IsNullOrWhiteSpace(taskName))
            return fallbackId.ToString("N");

        var sb = new StringBuilder(taskName.Length);
        bool prevDash = false;
        foreach (var ch in taskName.Trim().ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(ch))
            {
                sb.Append(ch);
                prevDash = false;
            }
            else if (!prevDash && sb.Length > 0)
            {
                sb.Append('-');
                prevDash = true;
            }
        }

        var slug = sb.ToString().Trim('-');
        return string.IsNullOrEmpty(slug) ? fallbackId.ToString("N") : slug;
    }

    public static string GetLatestLogPath(BackupTask task, string? defaultLogDir)
    {
        var root = GetLogsRootDirectory(defaultLogDir);
        var slug = ToLinuxSlug(task.Name, task.Id);
        return Path.Combine(root, $"{slug}.log");
    }

    public static string GetDryRunLogPath(BackupTask task, string? defaultLogDir)
    {
        var root = GetLogsRootDirectory(defaultLogDir);
        var slug = ToLinuxSlug(task.Name, task.Id);
        return Path.Combine(root, $"{slug}_dry-run.log");
    }

    public static string GetTaskHistoryDirectory(BackupTask task, string? defaultLogDir)
    {
        var root = GetLogsRootDirectory(defaultLogDir);
        var slug = ToLinuxSlug(task.Name, task.Id);
        return Path.Combine(root, "history", slug);
    }

    /// <summary>
    /// Archives a completed backup run log into the task's history folder,
    /// prunes archived logs beyond maxHistoryCount, and records metadata on the task.
    /// </summary>
    public static void RecordBackupRun(
        BackupTask task,
        RobocopySummary summary,
        string latestLogPath,
        string? defaultLogDir,
        int maxHistoryCount)
    {
        int retention = Math.Clamp(maxHistoryCount, 1, 100);
        var timestamp = DateTime.Now;
        var slug = ToLinuxSlug(task.Name, task.Id);
        var historyDir = GetTaskHistoryDirectory(task, defaultLogDir);
        string archivedLogPath = latestLogPath;

        if (File.Exists(latestLogPath))
        {
            Directory.CreateDirectory(historyDir);
            var archiveName = $"{slug}_{timestamp:yyyy-MM-dd_HHmmss}.log";
            archivedLogPath = Path.Combine(historyDir, archiveName);

            int suffix = 1;
            while (File.Exists(archivedLogPath))
            {
                archivedLogPath = Path.Combine(historyDir, $"{slug}_{timestamp:yyyy-MM-dd_HHmmss}_{suffix++}.log");
            }

            File.Copy(latestLogPath, archivedLogPath, overwrite: false);
            PruneOldLogs(historyDir, retention);
        }

        task.RunHistory.Insert(0, new RunHistoryEntry
        {
            Timestamp = timestamp,
            ExitCode = summary.ExitCode,
            StatusSummary = summary.ExitCodeMessage,
            FilesCopied = summary.FilesCopied,
            FilesFailed = summary.FilesFailed,
            FilesSkipped = summary.FilesSkipped,
            LogFilePath = archivedLogPath
        });

        if (task.RunHistory.Count > retention)
        {
            task.RunHistory.RemoveRange(retention, task.RunHistory.Count - retention);
        }
    }

    public static void RenameTaskHistory(string oldName, string newName, Guid taskId, string? defaultLogDir)
    {
        var oldSlug = ToLinuxSlug(oldName, taskId);
        var newSlug = ToLinuxSlug(newName, taskId);
        if (string.Equals(oldSlug, newSlug, StringComparison.Ordinal))
            return;

        var root = GetLogsRootDirectory(defaultLogDir);
        var oldLatest = Path.Combine(root, $"{oldSlug}.log");
        var newLatest = Path.Combine(root, $"{newSlug}.log");
        try
        {
            if (File.Exists(oldLatest) && !File.Exists(newLatest))
                File.Move(oldLatest, newLatest);

            var oldDry = Path.Combine(root, $"{oldSlug}_dry-run.log");
            var newDry = Path.Combine(root, $"{newSlug}_dry-run.log");
            if (File.Exists(oldDry) && !File.Exists(newDry))
                File.Move(oldDry, newDry);

            var oldHistoryDir = Path.Combine(root, "history", oldSlug);
            var newHistoryDir = Path.Combine(root, "history", newSlug);
            if (Directory.Exists(oldHistoryDir) && !Directory.Exists(newHistoryDir))
                Directory.Move(oldHistoryDir, newHistoryDir);
        }
        catch
        {
            // Best-effort rename of log files
        }
    }

    private static void PruneOldLogs(string historyDir, int maxKeep)
    {
        if (!Directory.Exists(historyDir)) return;

        var files = new DirectoryInfo(historyDir)
            .GetFiles("*.log")
            .OrderByDescending(f => f.CreationTimeUtc)
            .ThenByDescending(f => f.Name, StringComparer.Ordinal)
            .ToList();

        foreach (var file in files.Skip(maxKeep))
        {
            try
            {
                file.Delete();
            }
            catch
            {
                // Ignore locked files during cleanup
            }
        }
    }
}
