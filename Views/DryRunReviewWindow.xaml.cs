using System.Diagnostics;
using System.IO;
using System.Windows;
using RoboCopyGui.Models;

namespace RoboCopyGui.Views;

public partial class DryRunReviewWindow : Window
{
    public bool UserWantsToProceed { get; private set; } = false;
    private readonly string? _logPath;

    public DryRunReviewWindow(RobocopySummary summary, string? logPath = null, string? proceedCommand = null)
    {
        InitializeComponent();
        RoboCopyGui.Services.WindowHelper.ConfigureChildDialog(this);
        _logPath = logPath;

        TxtFilesCopied.Text = (summary.FilesCopied > 0 ? summary.FilesCopied : summary.NewFilesCount + summary.ModifiedFilesCount).ToString();
        TxtBytesCopied.Text = string.IsNullOrWhiteSpace(summary.BytesCopiedFormatted) ? "0 MB" : summary.BytesCopiedFormatted;
        TxtFilesDeleted.Text = (summary.FilesExtra > 0 ? summary.FilesExtra : summary.ExtraItemsToDeleteCount).ToString();
        TxtBytesDeleted.Text = string.IsNullOrWhiteSpace(summary.BytesExtraFormatted) ? "0 MB" : summary.BytesExtraFormatted;
        TxtDirsCount.Text = summary.DirsTotal.ToString();
        TxtExitCode.Text = summary.ExitCode.ToString();

        if (!string.IsNullOrEmpty(proceedCommand))
        {
            TxtProceedCommand.Text = proceedCommand;
        }

        GridChanges.ItemsSource = summary.Changes;
    }

    private void Proceed_Click(object sender, RoutedEventArgs e)
    {
        UserWantsToProceed = true;
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        UserWantsToProceed = false;
        DialogResult = false;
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
            DarkMessageBox.Show("No log file found for this dry run.", "Notice", MessageBoxButton.OK, MessageBoxImage.Information, this);
        }
    }
}
