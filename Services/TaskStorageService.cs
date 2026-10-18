using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml.Linq;
using RoboCopyGui.Models;

namespace RoboCopyGui.Services;

public class TaskStorageService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string DefaultTasksJsonPath { get; }
    public string DefaultSettingsJsonPath { get; }

    public TaskStorageService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dir = Path.Combine(appData, "RoboCopyGui");
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
        DefaultTasksJsonPath = Path.Combine(dir, "tasks.json");
        DefaultSettingsJsonPath = Path.Combine(dir, "settings.json");
    }

    public async Task<AppSettings> LoadSettingsAsync()
    {
        if (!File.Exists(DefaultSettingsJsonPath))
        {
            var defaults = new AppSettings
            {
                TasksFilePath = DefaultTasksJsonPath,
                DefaultLogDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RoboCopyGui", "logs"),
                UiFontScale = 1.0
            };
            await SaveSettingsAsync(defaults);
            return defaults;
        }

        try
        {
            var json = await File.ReadAllTextAsync(DefaultSettingsJsonPath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public async Task SaveSettingsAsync(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        await File.WriteAllTextAsync(DefaultSettingsJsonPath, json);
    }

    public async Task<List<BackupTask>> LoadTasksAsync(string? filePath = null)
    {
        var path = filePath ?? DefaultTasksJsonPath;
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            var json = await File.ReadAllTextAsync(path);
            var tasks = JsonSerializer.Deserialize<List<BackupTask>>(json, JsonOptions);
            return tasks ?? [];
        }
        catch
        {
            return [];
        }
    }

    public async Task SaveTasksAsync(List<BackupTask> tasks, string? filePath = null)
    {
        var path = filePath ?? DefaultTasksJsonPath;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(tasks, JsonOptions);
        await File.WriteAllTextAsync(path, json);
    }

    public static List<BackupTask> ImportFromRoboMirrorXml(string xmlPath)
    {
        var tasks = new List<BackupTask>();
        if (!File.Exists(xmlPath)) return tasks;

        var doc = XDocument.Load(xmlPath);
        var root = doc.Root;
        if (root == null) return tasks;

        foreach (var el in root.Elements("task"))
        {
            var task = new BackupTask();

            var guidAttr = el.Attribute("guid");
            if (guidAttr != null && Guid.TryParse(guidAttr.Value, out var guid))
            {
                task.Id = guid;
            }

            task.Source = el.Element("source")?.Value ?? string.Empty;
            task.Target = el.Element("target")?.Value ?? string.Empty;
            
            // Name defaults to Source folder name -> Target folder name
            var srcName = Path.GetFileName(task.Source.TrimEnd('\\'));
            if (string.IsNullOrWhiteSpace(srcName)) srcName = task.Source;
            task.Name = srcName;

            if (bool.TryParse(el.Element("useVolumeShadowCopy")?.Value, out var vss))
            {
                task.UseVolumeShadowCopy = vss;
            }

            if (bool.TryParse(el.Element("deleteExtraItems")?.Value, out var delExtra))
            {
                task.DeleteExtraItems = delExtra;
            }

            if (bool.TryParse(el.Element("overwriteNewerFiles")?.Value, out var overwriteNewer))
            {
                task.OverwriteNewerFiles = overwriteNewer;
            }

            task.ExcludedAttributes = el.Element("excludedAttributes")?.Value ?? string.Empty;
            task.ExtendedAttributes = el.Element("extendedAttributes")?.Value ?? string.Empty;

            var rawSwitches = el.Element("customRobocopySwitches")?.Value ?? string.Empty;
            task.CustomRobocopySwitches = rawSwitches;

            // Extract unilog path if embedded in custom switches
            ExtractSwitchesIntoModel(rawSwitches, task);

            tasks.Add(task);
        }

        return tasks;
    }

    private static void ExtractSwitchesIntoModel(string switches, BackupTask task)
    {
        if (string.IsNullOrWhiteSpace(switches)) return;

        var tokens = switches.Split([' '], StringSplitOptions.RemoveEmptyEntries);
        var remaining = new List<string>();

        for (int i = 0; i < tokens.Length; i++)
        {
            var t = tokens[i];
            if (t.StartsWith("/unilog:", StringComparison.OrdinalIgnoreCase))
            {
                task.CustomLogPath = t[8..].Trim('"');
            }
            else if (t.StartsWith("/log:", StringComparison.OrdinalIgnoreCase))
            {
                task.CustomLogPath = t[5..].Trim('"');
            }
            else if (t.StartsWith("/mt:", StringComparison.OrdinalIgnoreCase) && int.TryParse(t[4..], out var mt))
            {
                task.MultiThreadedCount = mt;
            }
            else if (t.StartsWith("/r:", StringComparison.OrdinalIgnoreCase) && int.TryParse(t[3..], out var r))
            {
                task.RetryCount = r;
            }
            else if (t.StartsWith("/w:", StringComparison.OrdinalIgnoreCase) && int.TryParse(t[3..], out var w))
            {
                task.WaitPerRetrySeconds = w;
            }
            else if (t.Equals("/fft", StringComparison.OrdinalIgnoreCase))
            {
                task.FatFileTimes = true;
            }
            else if (t.Equals("/tbd", StringComparison.OrdinalIgnoreCase))
            {
                task.WaitForShareHeader = true;
            }
            else if (t.Equals("/np", StringComparison.OrdinalIgnoreCase))
            {
                task.NoProgress = true;
            }
            else if (t.Equals("/ndl", StringComparison.OrdinalIgnoreCase))
            {
                task.NoDirectoryListings = true;
            }
            else if (t.Equals("/j", StringComparison.OrdinalIgnoreCase))
            {
                task.UnbufferedIo = true;
            }
            else if (t.Equals("/xd", StringComparison.OrdinalIgnoreCase))
            {
                // Grab following tokens until next switch starting with '/'
                while (i + 1 < tokens.Length && !tokens[i + 1].StartsWith('/'))
                {
                    i++;
                    task.ExcludedDirectories.Add(tokens[i].Trim('"'));
                }
            }
            else if (t.Equals("/xf", StringComparison.OrdinalIgnoreCase))
            {
                while (i + 1 < tokens.Length && !tokens[i + 1].StartsWith('/'))
                {
                    i++;
                    task.ExcludedFiles.Add(tokens[i].Trim('"'));
                }
            }
            else if (t.Equals("/tee", StringComparison.OrdinalIgnoreCase) || t.Equals("/e", StringComparison.OrdinalIgnoreCase))
            {
                // Covered by our built-in engine logic
            }
            else
            {
                remaining.Add(t);
            }
        }

        task.CustomRobocopySwitches = string.Join(" ", remaining);
    }
}
