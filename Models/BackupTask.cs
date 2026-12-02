using System.Text.Json.Serialization;

namespace RoboCopyGui.Models;

public class BackupTask
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("source")]
    public string Source { get; set; } = string.Empty;

    [JsonPropertyName("target")]
    public string Target { get; set; } = string.Empty;

    [JsonPropertyName("deleteExtraItems")]
    public bool DeleteExtraItems { get; set; } = true; // Mirrors target with source

    [JsonPropertyName("overwriteNewerFiles")]
    public bool OverwriteNewerFiles { get; set; } = false;

    [JsonPropertyName("copySubdirectoriesIncludingEmpty")]
    public bool CopySubdirectoriesIncludingEmpty { get; set; } = true; // /E

    [JsonPropertyName("useVolumeShadowCopy")]
    public bool UseVolumeShadowCopy { get; set; } = false;

    [JsonPropertyName("fatFileTimes")]
    public bool FatFileTimes { get; set; } = true; // /FFT (useful for FAT/Samba/NAS)

    [JsonPropertyName("multiThreadedCount")]
    public int MultiThreadedCount { get; set; } = 8; // /MT:8

    [JsonPropertyName("retryCount")]
    public int RetryCount { get; set; } = 1; // /R:1

    [JsonPropertyName("waitPerRetrySeconds")]
    public int WaitPerRetrySeconds { get; set; } = 1; // /W:1

    [JsonPropertyName("waitForShareHeaderSec")]
    public bool WaitForShareHeader { get; set; } = true; // /TBD

    [JsonPropertyName("noProgress")]
    public bool NoProgress { get; set; } = true; // /NP (essential for clean logs)

    [JsonPropertyName("noDirectoryListings")]
    public bool NoDirectoryListings { get; set; } = false; // /NDL

    [JsonPropertyName("excludedDirectories")]
    public List<string> ExcludedDirectories { get; set; } = []; // /XD

    [JsonPropertyName("excludedFiles")]
    public List<string> ExcludedFiles { get; set; } = []; // /XF

    [JsonPropertyName("excludedAttributes")]
    public string ExcludedAttributes { get; set; } = string.Empty; // /XA:

    [JsonPropertyName("extendedAttributes")]
    public string ExtendedAttributes { get; set; } = string.Empty;

    [JsonPropertyName("unbufferedIo")]
    public bool UnbufferedIo { get; set; } = false; // /J (high performance for large media files)

    [JsonPropertyName("customRobocopySwitches")]
    public string CustomRobocopySwitches { get; set; } = string.Empty;

    [JsonPropertyName("customLogPath")]
    public string CustomLogPath { get; set; } = string.Empty;

    [JsonPropertyName("lastRunTime")]
    public DateTime? LastRunTime { get; set; }

    [JsonPropertyName("lastExitCode")]
    public int? LastExitCode { get; set; }

    [JsonPropertyName("lastStatusSummary")]
    public string LastStatusSummary { get; set; } = string.Empty;

    [JsonPropertyName("runHistory")]
    public List<RunHistoryEntry> RunHistory { get; set; } = [];
}
