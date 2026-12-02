using System.Text.Json.Serialization;

namespace RoboCopyGui.Models;

public class RunHistoryEntry
{
    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; }

    [JsonPropertyName("exitCode")]
    public int ExitCode { get; set; }

    [JsonPropertyName("statusSummary")]
    public string StatusSummary { get; set; } = string.Empty;

    [JsonPropertyName("filesCopied")]
    public int FilesCopied { get; set; }

    [JsonPropertyName("filesFailed")]
    public int FilesFailed { get; set; }

    [JsonPropertyName("filesSkipped")]
    public int FilesSkipped { get; set; }

    [JsonPropertyName("logFilePath")]
    public string LogFilePath { get; set; } = string.Empty;
}
