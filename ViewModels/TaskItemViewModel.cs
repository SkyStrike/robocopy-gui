using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RoboCopyGui.Models;

namespace RoboCopyGui.ViewModels;

public partial class TaskItemViewModel : ObservableObject
{
    public BackupTask Model { get; }

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private string _source;

    [ObservableProperty]
    private string _target;

    [ObservableProperty]
    private string _statusSummary;

    [ObservableProperty]
    private DateTime? _lastRun;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isSelectedForQueue;

    public string DefaultLogDirectory { get; set; } = string.Empty;

    public string LogFilePath
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Model.CustomLogPath))
                return Model.CustomLogPath;

            var safeName = string.Join("_", Name.Split(Path.GetInvalidFileNameChars()));
            if (string.IsNullOrWhiteSpace(safeName)) safeName = Model.Id.ToString();
            var logsDir = !string.IsNullOrWhiteSpace(DefaultLogDirectory)
                ? DefaultLogDirectory
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RoboCopyGui", "logs");
            return Path.Combine(logsDir, $"{safeName}.log");
        }
    }

    public string CommandLinePreview
    {
        get
        {
            var engine = new RoboCopyGui.Services.RobocopyEngine();
            var args = engine.BuildArguments(Model, isDryRun: false);
            args.Add($"/UNILOG:\"{LogFilePath}\"");
            return "robocopy " + string.Join(" ", args);
        }
    }

    public string DryRunCommandLinePreview
    {
        get
        {
            var engine = new RoboCopyGui.Services.RobocopyEngine();
            var args = engine.BuildArguments(Model, isDryRun: true);
            args.Add($"/UNILOG:\"{LogFilePath}\"");
            return "robocopy " + string.Join(" ", args);
        }
    }

    public TaskItemViewModel(BackupTask model)
    {
        Model = model;
        _name = string.IsNullOrWhiteSpace(model.Name) ? (Path.GetFileName(model.Source.TrimEnd('\\')) ?? "Backup Task") : model.Name;
        _source = model.Source;
        _target = model.Target;
        _statusSummary = model.LastStatusSummary;
        _lastRun = model.LastRunTime;
    }

    public void UpdateStatus(string status, int exitCode)
    {
        StatusSummary = status;
        LastRun = DateTime.Now;
        Model.LastStatusSummary = status;
        Model.LastExitCode = exitCode;
        Model.LastRunTime = LastRun;
    }

    public void SyncFromModel()
    {
        Name = Model.Name;
        Source = Model.Source;
        Target = Model.Target;
        StatusSummary = Model.LastStatusSummary;
        LastRun = Model.LastRunTime;
    }
}
