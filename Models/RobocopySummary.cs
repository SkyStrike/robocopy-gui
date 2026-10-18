using System.Text.RegularExpressions;

namespace RoboCopyGui.Models;

public enum ChangeType
{
    NewFile,
    NewerFile,
    OlderFile,
    ChangedFile,
    ExtraFile,       // Target file will be deleted
    ExtraDirectory,  // Target directory will be deleted
    NewDirectory,
    Unknown
}

public class RobocopyChangeItem
{
    public ChangeType Type { get; set; } = ChangeType.Unknown;
    public string Path { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public long? SizeBytes { get; set; }
}

public class RobocopySummary
{
    public int DirsTotal { get; set; }
    public int DirsCopied { get; set; }
    public int DirsSkipped { get; set; }
    public int DirsMismatch { get; set; }
    public int DirsFailed { get; set; }
    public int DirsExtra { get; set; }

    public int FilesTotal { get; set; }
    public int FilesCopied { get; set; }
    public int FilesSkipped { get; set; }
    public int FilesMismatch { get; set; }
    public int FilesFailed { get; set; }
    public int FilesExtra { get; set; }

    public string SpeedFormatted { get; set; } = string.Empty;
    public string TotalTimeFormatted { get; set; } = string.Empty;
    public string BytesCopiedFormatted { get; set; } = "0 MB";
    public string BytesExtraFormatted { get; set; } = "0 MB";
    public int ExitCode { get; set; }

    public List<RobocopyChangeItem> Changes { get; set; } = [];

    public int NewFilesCount => Changes.Count(c => c.Type == ChangeType.NewFile);
    public int ModifiedFilesCount => Changes.Count(c => c.Type == ChangeType.NewerFile || c.Type == ChangeType.OlderFile || c.Type == ChangeType.ChangedFile);
    public int ExtraItemsToDeleteCount => Changes.Count(c => c.Type == ChangeType.ExtraFile || c.Type == ChangeType.ExtraDirectory);

    public bool HasErrors => ExitCode >= 8 || DirsFailed > 0 || FilesFailed > 0;
    
    public string ExitCodeMessage => ExitCode switch
    {
        0 => "No changes - Source and destination are identical.",
        1 => "Success - All files copied successfully.",
        2 => "Success - Extra files/directories were found and/or removed.",
        3 => "Success - Some files were copied, and extra files were removed.",
        4 => "Mismatch - Mismatched files or directories were detected.",
        5 => "Files copied with mismatches.",
        6 => "Extra files present with mismatches.",
        7 => "Files copied, extra files removed, and mismatches present.",
        >= 8 => $"Robocopy error occurred (Exit code {ExitCode}). Check log for details.",
        _ => $"Finished with code {ExitCode}"
    };
}
