using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using RoboCopyGui.Models;
using RoboCopyGui.Services;
using RoboCopyGui.Views;

namespace RoboCopyGui.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly TaskStorageService _storageService;
    private readonly RobocopyEngine _engine;
    private CancellationTokenSource? _currentCts;

    [ObservableProperty]
    private ObservableCollection<TaskItemViewModel> _tasks = [];

    [ObservableProperty]
    private TaskItemViewModel? _selectedTask;

    [ObservableProperty]
    private string _liveLogOutput = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    private double _uiFontScale = 1.0;

    private AppSettings _appSettings = new();

    public MainViewModel()
    {
        _storageService = new TaskStorageService();
        _engine = new RobocopyEngine();
        _engine.OutputReceived += OnEngineOutput;
    }

    public async Task InitializeAsync()
    {
        _appSettings = await _storageService.LoadSettingsAsync();
        UiFontScale = _appSettings.UiFontScale > 0 ? _appSettings.UiFontScale : 1.0;

        var tasks = await _storageService.LoadTasksAsync(_appSettings.TasksFilePath);

        // If no tasks exist yet, check if user-reference/tasks.xml is present and automatically import it
        if (tasks.Count == 0)
        {
            var userRefXml = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "user-reference", "tasks.xml");
            if (!File.Exists(userRefXml))
            {
                // Fallback to project root check
                userRefXml = Path.Combine(Directory.GetCurrentDirectory(), "user-reference", "tasks.xml");
            }

            if (File.Exists(userRefXml))
            {
                tasks = TaskStorageService.ImportFromRoboMirrorXml(userRefXml);
                await _storageService.SaveTasksAsync(tasks, _appSettings.TasksFilePath);
                StatusMessage = $"Imported {tasks.Count} tasks from user-reference/tasks.xml";
            }
        }

        Tasks.Clear();
        foreach (var t in tasks)
        {
            Tasks.Add(new TaskItemViewModel(t) { DefaultLogDirectory = _appSettings.DefaultLogDirectory });
        }

        if (Tasks.Count > 0)
        {
            SelectedTask = Tasks[0];
        }
    }

    [RelayCommand]
    private async Task OpenSettingsAsync()
    {
        var settingsWin = new SettingsWindow(_appSettings);
        if (settingsWin.ShowDialog() == true)
        {
            _appSettings = settingsWin.Settings;
            UiFontScale = _appSettings.UiFontScale;
            await _storageService.SaveSettingsAsync(_appSettings);

            // Update DefaultLogDirectory on all loaded tasks
            foreach (var t in Tasks)
            {
                t.DefaultLogDirectory = _appSettings.DefaultLogDirectory;
            }

            if (settingsWin.RequireXmlImport && !string.IsNullOrEmpty(settingsWin.SelectedXmlPath))
            {
                var imported = TaskStorageService.ImportFromRoboMirrorXml(settingsWin.SelectedXmlPath);
                int added = AddImportedTasks(imported);
                await SaveTasksInternalAsync();
                StatusMessage = $"Imported {added} task(s) from XML.";
            }
            else if (settingsWin.TasksPathChanged)
            {
                // Reload from new tasks location
                var reloaded = await _storageService.LoadTasksAsync(_appSettings.TasksFilePath);
                Tasks.Clear();
                foreach (var t in reloaded)
                {
                    Tasks.Add(new TaskItemViewModel(t) { DefaultLogDirectory = _appSettings.DefaultLogDirectory });
                }
                SelectedTask = Tasks.FirstOrDefault();
                StatusMessage = $"Loaded {Tasks.Count} tasks from '{_appSettings.TasksFilePath}'.";
            }
        }
    }

    private int AddImportedTasks(List<BackupTask> importedTasks)
    {
        int addedCount = 0;
        foreach (var task in importedTasks)
        {
            // Check if exact duplicate already exists (same source and target)
            var exactMatch = Tasks.FirstOrDefault(t =>
                string.Equals(t.Source.TrimEnd('\\'), task.Source.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(t.Target.TrimEnd('\\'), task.Target.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));

            if (exactMatch != null)
            {
                // Update existing task properties from import
                exactMatch.Model.DeleteExtraItems = task.DeleteExtraItems;
                exactMatch.Model.CopySubdirectoriesIncludingEmpty = task.CopySubdirectoriesIncludingEmpty;
                exactMatch.Model.OverwriteNewerFiles = task.OverwriteNewerFiles;
                exactMatch.Model.FatFileTimes = task.FatFileTimes;
                exactMatch.Model.UnbufferedIo = task.UnbufferedIo;
                exactMatch.Model.WaitForShareHeader = task.WaitForShareHeader;
                exactMatch.Model.MultiThreadedCount = task.MultiThreadedCount;
                exactMatch.Model.RetryCount = task.RetryCount;
                exactMatch.Model.WaitPerRetrySeconds = task.WaitPerRetrySeconds;
                exactMatch.Model.ExcludedDirectories = task.ExcludedDirectories;
                exactMatch.Model.ExcludedFiles = task.ExcludedFiles;
                exactMatch.SyncFromModel();
                continue;
            }

            // If name already exists for a different task, generate unique suffix e.g. "Music (1)"
            var baseName = task.Name;
            var uniqueName = baseName;
            int counter = 1;
            while (Tasks.Any(t => string.Equals(t.Name, uniqueName, StringComparison.OrdinalIgnoreCase)))
            {
                uniqueName = $"{baseName} ({counter})";
                counter++;
            }
            task.Name = uniqueName;

            Tasks.Add(new TaskItemViewModel(task) { DefaultLogDirectory = _appSettings.DefaultLogDirectory });
            addedCount++;
        }

        return addedCount;
    }

    private void OnEngineOutput(string line)
    {
        Application.Current.Dispatcher.InvokeAsync(() =>
        {
            if (string.IsNullOrEmpty(LiveLogOutput))
            {
                LiveLogOutput = line;
            }
            else
            {
                LiveLogOutput += Environment.NewLine + line;
            }

            if (LiveLogOutput.Length > 100000)
            {
                LiveLogOutput = LiveLogOutput[^50000..];
            }
        });
    }

    [RelayCommand]
    private void AddTask()
    {
        var existingNames = Tasks.Select(t => t.Name);
        var editor = new TaskEditorWindow(existing: null, existingNames, _appSettings.DefaultLogDirectory);
        if (editor.ShowDialog() == true)
        {
            var taskVm = new TaskItemViewModel(editor.TaskItem) { DefaultLogDirectory = _appSettings.DefaultLogDirectory };
            Tasks.Add(taskVm);
            SelectedTask = taskVm;
            _ = SaveTasksInternalAsync();
        }
    }

    [RelayCommand]
    private void EditTask()
    {
        if (SelectedTask == null) return;
        var oldName = SelectedTask.Model.Name;
        var otherNames = Tasks.Where(t => t != SelectedTask).Select(t => t.Name);
        var editor = new TaskEditorWindow(SelectedTask.Model, otherNames, _appSettings.DefaultLogDirectory);
        if (editor.ShowDialog() == true)
        {
            if (!string.Equals(oldName, SelectedTask.Model.Name, StringComparison.Ordinal))
            {
                LogHistoryService.RenameTaskHistory(oldName, SelectedTask.Model.Name, SelectedTask.Model.Id, _appSettings.DefaultLogDirectory);
            }
            SelectedTask.SyncFromModel();
            _ = SaveTasksInternalAsync();
        }
    }

    [RelayCommand]
    private void DeleteTask(System.Collections.IList? selectedItems)
    {
        var itemsToDelete = selectedItems?.OfType<TaskItemViewModel>().ToList() 
                            ?? (SelectedTask != null ? new List<TaskItemViewModel> { SelectedTask } : []);

        if (itemsToDelete.Count == 0) return;

        string confirmMsg = itemsToDelete.Count == 1
            ? $"Are you sure you want to delete task '{itemsToDelete[0].Name}'?"
            : $"Are you sure you want to delete these {itemsToDelete.Count} tasks?\n\n" + string.Join("\n", itemsToDelete.Select(t => $"• {t.Name}"));

        var result = DarkMessageBox.Show(confirmMsg, "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result == MessageBoxResult.Yes)
        {
            foreach (var item in itemsToDelete)
            {
                Tasks.Remove(item);
            }
            SelectedTask = Tasks.FirstOrDefault();
            _ = SaveTasksInternalAsync();
        }
    }

    [RelayCommand]
    private async Task ImportTasksXmlAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import RoboMirror tasks.xml",
            Filter = "XML files (*.xml)|*.xml|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            var imported = TaskStorageService.ImportFromRoboMirrorXml(dialog.FileName);
            if (imported.Count > 0)
            {
                int added = AddImportedTasks(imported);
                await SaveTasksInternalAsync();
                DarkMessageBox.Show($"Successfully processed {imported.Count} task(s) from XML ({added} new added, others updated/renamed).", "Import Successful", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                DarkMessageBox.Show("No tasks found in the selected XML file.", "Import Notice", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }

    [RelayCommand]
    private async Task RunTaskDirectAsync(TaskItemViewModel? target)
    {
        var taskVm = target ?? SelectedTask;
        if (taskVm == null) return;

        var summary = await RunTaskAsync(taskVm, isDryRun: false);
        if (summary != null)
        {
            if (summary.ExitCode >= 8)
            {
                DarkMessageBox.Show(
                    $"Backup completed with errors!\n\nStatus: {summary.ExitCodeMessage}\n\nPlease check the execution log for details.",
                    "Backup Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }

            var reportWindow = new ExecutionReportWindow(summary, taskVm.Name, taskVm.LogFilePath);
            reportWindow.ShowDialog();
        }
    }

    [RelayCommand]
    private async Task SimulateTaskAsync(TaskItemViewModel? target)
    {
        var taskVm = target ?? SelectedTask;
        if (taskVm == null) return;

        var summary = await RunTaskAsync(taskVm, isDryRun: true);
        if (summary == null) return;

        if (summary.ExitCode >= 8)
        {
            DarkMessageBox.Show(
                $"Simulation completed with errors!\n\nStatus: {summary.ExitCodeMessage}\n\nPlease verify source and destination paths.",
                "Simulation Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        // Show change review window
        var reviewWindow = new DryRunReviewWindow(summary, taskVm.DryRunLogFilePath, taskVm.CommandLinePreview);
        reviewWindow.ShowDialog();

        if (reviewWindow.UserWantsToProceed)
        {
            var runSummary = await RunTaskAsync(taskVm, isDryRun: false);
            if (runSummary != null)
            {
                if (runSummary.ExitCode >= 8)
                {
                    DarkMessageBox.Show(
                        $"Backup completed with errors!\n\nStatus: {runSummary.ExitCodeMessage}\n\nPlease check the execution log for details.",
                        "Backup Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }

                var reportWindow = new ExecutionReportWindow(runSummary, taskVm.Name, taskVm.LogFilePath);
                reportWindow.ShowDialog();
            }
        }
    }

    [RelayCommand]
    private void SelectAllTasks()
    {
        foreach (var task in Tasks)
        {
            task.IsSelectedForQueue = true;
        }
    }

    [RelayCommand]
    private void DeselectAllTasks()
    {
        foreach (var task in Tasks)
        {
            task.IsSelectedForQueue = false;
        }
    }

    [RelayCommand]
    private async Task RunQueueAsync()
    {
        var queue = Tasks.Where(t => t.IsSelectedForQueue).ToList();
        if (queue.Count == 0)
        {
            if (SelectedTask != null)
            {
                queue.Add(SelectedTask);
            }
            else
            {
                MessageBox.Show("Please check one or more tasks to run in queue.", "Queue Empty", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
        }

        var queueDialog = new QueueRunDialog(queue);
        if (queueDialog.ShowDialog() != true)
        {
            return;
        }

        var mode = queueDialog.SelectedMode;
        int total = queue.Count;
        int completed = 0;
        int skipped = 0;
        int failed = 0;

        for (int i = 0; i < queue.Count; i++)
        {
            if (_currentCts != null && _currentCts.IsCancellationRequested)
            {
                break;
            }

            var taskVm = queue[i];
            SelectedTask = taskVm;

            if (mode == QueueExecutionMode.BulkDryRunOnly)
            {
                StatusMessage = $"[Queue {i + 1}/{total} - Dry Run] Simulating '{taskVm.Name}'...";
                var drySummary = await RunTaskAsync(taskVm, isDryRun: true);
                if (drySummary != null)
                {
                    if (drySummary.ExitCode >= 8) failed++;
                    else completed++;
                }
                else
                {
                    break;
                }
            }
            else if (mode == QueueExecutionMode.InteractiveDryRun)
            {
                StatusMessage = $"[Queue {i + 1}/{total} - Dry Run] Simulating '{taskVm.Name}'...";
                var drySummary = await RunTaskAsync(taskVm, isDryRun: true);
                if (drySummary == null)
                {
                    break; // Cancelled
                }

                // Show change review window with Proceed / Skip option
                var review = new DryRunReviewWindow(drySummary, taskVm.DryRunLogFilePath, taskVm.CommandLinePreview);
                review.ShowDialog();

                if (review.UserWantsToProceed)
                {
                    StatusMessage = $"[Queue {i + 1}/{total} - Backup] Copying '{taskVm.Name}'...";
                    var runSummary = await RunTaskAsync(taskVm, isDryRun: false);
                    if (runSummary != null)
                    {
                        if (runSummary.ExitCode >= 8) failed++;
                        else completed++;
                    }
                    else
                    {
                        break;
                    }
                }
                else
                {
                    skipped++;
                    StatusMessage = $"[Queue {i + 1}/{total}] Skipped '{taskVm.Name}'.";
                }
            }
            else // QueueExecutionMode.Direct
            {
                StatusMessage = $"[Queue {i + 1}/{total} - Backup] Running '{taskVm.Name}'...";
                var summary = await RunTaskAsync(taskVm, isDryRun: false);
                if (summary != null)
                {
                    if (summary.ExitCode >= 8) failed++;
                    else completed++;
                }
                else
                {
                    break;
                }
            }
        }

        var modeLabel = mode switch
        {
            QueueExecutionMode.BulkDryRunOnly => "Bulk dry run",
            QueueExecutionMode.InteractiveDryRun => "Interactive queue run",
            _ => "Direct backup queue"
        };

        StatusMessage = $"{modeLabel} finished: {completed} completed, {skipped} skipped, {failed} failed out of {total}.";
        DarkMessageBox.Show(
            $"{modeLabel} finished!\n\nTotal tasks: {total}\nCompleted: {completed}\nSkipped: {skipped}\nFailed/Errors: {failed}",
            "Queue Execution Complete",
            MessageBoxButton.OK,
            failed > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
    }

    [RelayCommand]
    private void ViewTaskHistory(TaskItemViewModel? target)
    {
        var taskVm = target ?? SelectedTask;
        if (taskVm == null) return;

        var historyWindow = new TaskHistoryWindow(taskVm.Model, _appSettings.DefaultLogDirectory);
        historyWindow.ShowDialog();
    }

    [RelayCommand]
    private void OpenLogInEditor(TaskItemViewModel? target)
    {
        var taskVm = target ?? SelectedTask;
        if (taskVm == null) return;

        var logPath = taskVm.LogFilePath;
        if (File.Exists(logPath))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = logPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Could not open log file in default editor: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        else
        {
            DarkMessageBox.Show($"Log file does not exist yet at:\n{logPath}", "Notice", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    [RelayCommand]
    private void CancelCurrentRun()
    {
        if (_currentCts != null && !_currentCts.IsCancellationRequested)
        {
            _currentCts.Cancel();
            StatusMessage = "Cancelling task...";
        }
    }

    private async Task<RobocopySummary?> RunTaskAsync(TaskItemViewModel taskVm, bool isDryRun)
    {
        if (IsBusy) return null;

        IsBusy = true;
        taskVm.IsBusy = true;
        LiveLogOutput = string.Empty;
        _currentCts = new CancellationTokenSource();

        StatusMessage = $"{(isDryRun ? "[Simulate]" : "[Backup]")} Running '{taskVm.Name}'...";

        try
        {
            var effectiveLogPath = isDryRun ? taskVm.DryRunLogFilePath : taskVm.LogFilePath;
            var summary = await _engine.ExecuteAsync(taskVm.Model, isDryRun, effectiveLogPath, _appSettings.DefaultLogDirectory, _currentCts.Token);

            if (!isDryRun)
            {
                LogHistoryService.RecordBackupRun(
                    taskVm.Model,
                    summary,
                    effectiveLogPath,
                    _appSettings.DefaultLogDirectory,
                    _appSettings.MaxLogHistoryCount);
                taskVm.UpdateStatus(summary.ExitCodeMessage, summary.ExitCode);
                await SaveTasksInternalAsync();
            }

            StatusMessage = $"{(isDryRun ? "Simulation" : "Backup")} completed. {summary.ExitCodeMessage}";
            return summary;
        }
        catch (OperationCanceledException)
        {
            if (!isDryRun)
            {
                taskVm.UpdateStatus("Cancelled by user", -1);
                await SaveTasksInternalAsync();
            }
            StatusMessage = "Execution cancelled by user.";
            return null;
        }
        catch (Exception ex)
        {
            if (!isDryRun)
            {
                taskVm.UpdateStatus($"Error: {ex.Message}", -1);
                await SaveTasksInternalAsync();
            }
            StatusMessage = $"Execution failed: {ex.Message}";
            DarkMessageBox.Show($"Failed to execute task: {ex.Message}", "Execution Error", MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }
        finally
        {
            IsBusy = false;
            taskVm.IsBusy = false;
            _currentCts = null;
        }
    }

    public AppSettings Settings => _appSettings;

    public async Task SaveWindowDimensionsAsync(double width, double height, bool isMaximized)
    {
        _appSettings.WindowWidth = width;
        _appSettings.WindowHeight = height;
        _appSettings.IsMaximized = isMaximized;
        await _storageService.SaveSettingsAsync(_appSettings);
    }

    private async Task SaveTasksInternalAsync()
    {
        var list = Tasks.Select(t => t.Model).ToList();
        await _storageService.SaveTasksAsync(list, _appSettings.TasksFilePath);
    }
}
