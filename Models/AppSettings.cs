using System.Text.Json.Serialization;

namespace RoboCopyGui.Models;

public class AppSettings
{
    [JsonPropertyName("tasksFilePath")]
    public string TasksFilePath { get; set; } = string.Empty;

    [JsonPropertyName("defaultLogDirectory")]
    public string DefaultLogDirectory { get; set; } = string.Empty;

    [JsonPropertyName("uiFontScale")]
    public double UiFontScale { get; set; } = 1.0;

    [JsonPropertyName("windowWidth")]
    public double WindowWidth { get; set; } = 1000;

    [JsonPropertyName("windowHeight")]
    public double WindowHeight { get; set; } = 700;

    [JsonPropertyName("isMaximized")]
    public bool IsMaximized { get; set; } = false;

    [JsonPropertyName("maxLogHistoryCount")]
    public int MaxLogHistoryCount { get; set; } = 10;
}
