using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using RoboCopyGui.Models;
using RoboCopyGui.Services;

namespace RoboCopyGui.Views;

public partial class TaskHistoryWindow : Window
{
    private readonly string _historyDir;

    public TaskHistoryWindow(BackupTask task, string? defaultLogDir)
    {
        InitializeComponent();
        WindowHelper.ConfigureChildDialog(this);

        _historyDir = LogHistoryService.GetTaskHistoryDirectory(task, defaultLogDir);
        TxtHeader.Text = $"Run History: {task.Name}";
        TxtSubHeader.Text = task.RunHistory.Count > 0
            ? $"Showing last {task.RunHistory.Count} backup run(s) (double-click a row to open its log)."
            : "No backup runs recorded yet (dry runs are excluded from history).";

        GridHistory.ItemsSource = task.RunHistory;
        if (task.RunHistory.Count > 0)
        {
            GridHistory.SelectedIndex = 0;
        }
    }

    private void GridHistory_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        OpenSelectedLog();
    }

    private void OpenSelectedLog_Click(object sender, RoutedEventArgs e)
    {
        OpenSelectedLog();
    }

    private void OpenSelectedLog()
    {
        if (GridHistory.SelectedItem is not RunHistoryEntry entry)
        {
            DarkMessageBox.Show("Please select a run from the history list.", "Notice", MessageBoxButton.OK, MessageBoxImage.Information, this);
            return;
        }

        if (File.Exists(entry.LogFilePath))
        {
            Process.Start(new ProcessStartInfo { FileName = entry.LogFilePath, UseShellExecute = true });
        }
        else
        {
            DarkMessageBox.Show($"Log file was not found at:\n{entry.LogFilePath}", "Notice", MessageBoxButton.OK, MessageBoxImage.Warning, this);
        }
    }

    private void OpenHistoryFolder_Click(object sender, RoutedEventArgs e)
    {
        if (Directory.Exists(_historyDir))
        {
            Process.Start(new ProcessStartInfo { FileName = _historyDir, UseShellExecute = true });
        }
        else
        {
            DarkMessageBox.Show("History folder does not exist yet for this task.", "Notice", MessageBoxButton.OK, MessageBoxImage.Information, this);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
