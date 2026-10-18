using System.Diagnostics;
using System.IO;
using System.Windows;
using RoboCopyGui.Models;

namespace RoboCopyGui.Views;

public partial class ExecutionReportWindow : Window
{
    private readonly string? _logPath;

    public ExecutionReportWindow(RobocopySummary summary, string taskName, string? logPath = null)
    {
        InitializeComponent();
        RoboCopyGui.Services.WindowHelper.ConfigureChildDialog(this);
        _logPath = logPath;

        TxtTitle.Text = $"Backup Run Report: {taskName}";
        TxtStatus.Text = summary.ExitCodeMessage;

        TxtFilesCopied.Text = summary.FilesCopied.ToString();
        TxtBytesCopied.Text = string.IsNullOrWhiteSpace(summary.BytesCopiedFormatted) ? "0 MB" : summary.BytesCopiedFormatted;
        TxtFilesDeleted.Text = summary.FilesExtra.ToString();
        TxtBytesDeleted.Text = string.IsNullOrWhiteSpace(summary.BytesExtraFormatted) ? "0 MB" : summary.BytesExtraFormatted;
        TxtFilesSkipped.Text = summary.FilesSkipped.ToString();
        TxtSpeed.Text = string.IsNullOrWhiteSpace(summary.SpeedFormatted) ? "-" : summary.SpeedFormatted;

        GridProcessedItems.ItemsSource = summary.Changes;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_logPath) && File.Exists(_logPath))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _logPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Failed to open log file: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error, this);
            }
        }
        else
        {
            DarkMessageBox.Show("No log file found for this run.", "Notice", MessageBoxButton.OK, MessageBoxImage.Information, this);
        }
    }
}
