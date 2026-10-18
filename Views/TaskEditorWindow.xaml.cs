using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RoboCopyGui.Models;
using RoboCopyGui.Services;

namespace RoboCopyGui.Views;

public partial class TaskEditorWindow : Window
{
    public BackupTask TaskItem { get; }
    private readonly RobocopyEngine _engine = new();

    public TaskEditorWindow(BackupTask? existing = null)
    {
        InitializeComponent();
        WindowHelper.ConfigureChildDialog(this);
        TaskItem = existing ?? new BackupTask();

        TxtName.Text = TaskItem.Name;
        TxtSource.Text = TaskItem.Source;
        TxtTarget.Text = TaskItem.Target;
        TxtLogPath.Text = TaskItem.CustomLogPath;

        ChkDeleteExtra.IsChecked = TaskItem.DeleteExtraItems;
        ChkSubdirs.IsChecked = TaskItem.CopySubdirectoriesIncludingEmpty;
        ChkOverwriteNewer.IsChecked = TaskItem.OverwriteNewerFiles;
        ChkFatTimes.IsChecked = TaskItem.FatFileTimes;
        ChkUnbuffered.IsChecked = TaskItem.UnbufferedIo;
        ChkVss.IsChecked = TaskItem.UseVolumeShadowCopy;
        ChkTbd.IsChecked = TaskItem.WaitForShareHeader;

        TxtMt.Text = TaskItem.MultiThreadedCount.ToString();
        TxtRetries.Text = TaskItem.RetryCount.ToString();
        TxtWait.Text = TaskItem.WaitPerRetrySeconds.ToString();

        TxtXd.Text = string.Join(" ", TaskItem.ExcludedDirectories);
        TxtXf.Text = string.Join(" ", TaskItem.ExcludedFiles);

        TxtCustomSwitches.Text = TaskItem.CustomRobocopySwitches;

        UpdateCommandPreview();
    }

    private void ControlValuesChanged(object sender, RoutedEventArgs e)
    {
        UpdateCommandPreview();
    }

    private void ControlValuesChanged(object sender, TextChangedEventArgs e)
    {
        UpdateCommandPreview();
    }

    private void UpdateCommandPreview()
    {
        if (TxtCommandPreview == null) return;

        var tempTask = new BackupTask
        {
            Source = string.IsNullOrWhiteSpace(TxtSource.Text) ? "C:\\Source" : TxtSource.Text.Trim(),
            Target = string.IsNullOrWhiteSpace(TxtTarget.Text) ? "D:\\Target" : TxtTarget.Text.Trim(),
            DeleteExtraItems = ChkDeleteExtra.IsChecked ?? true,
            CopySubdirectoriesIncludingEmpty = ChkSubdirs.IsChecked ?? true,
            OverwriteNewerFiles = ChkOverwriteNewer.IsChecked ?? false,
            FatFileTimes = ChkFatTimes.IsChecked ?? true,
            UnbufferedIo = ChkUnbuffered.IsChecked ?? false,
            UseVolumeShadowCopy = ChkVss.IsChecked ?? false,
            WaitForShareHeader = ChkTbd.IsChecked ?? true,
            MultiThreadedCount = int.TryParse(TxtMt.Text, out var mt) ? mt : 8,
            RetryCount = int.TryParse(TxtRetries.Text, out var r) ? r : 1,
            WaitPerRetrySeconds = int.TryParse(TxtWait.Text, out var w) ? w : 1,
            ExcludedDirectories = TxtXd.Text.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).ToList(),
            ExcludedFiles = TxtXf.Text.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).ToList(),
            CustomRobocopySwitches = TxtCustomSwitches.Text.Trim()
        };

        var args = _engine.BuildArguments(tempTask, isDryRun: false);
        var previewLogPath = !string.IsNullOrWhiteSpace(TxtLogPath.Text) ? TxtLogPath.Text.Trim() : "<Dedicated Log Path>";
        args.Add($"/UNILOG:\"{previewLogPath}\"");
        TxtCommandPreview.Text = "robocopy " + string.Join(" ", args);
    }

    private void ApplyGeneralPreset_Click(object sender, RoutedEventArgs e)
    {
        ChkDeleteExtra.IsChecked = true;
        ChkSubdirs.IsChecked = true;
        ChkOverwriteNewer.IsChecked = false;
        ChkFatTimes.IsChecked = true;
        ChkUnbuffered.IsChecked = false;
        ChkTbd.IsChecked = true;
        TxtMt.Text = "8";
        TxtRetries.Text = "1";
        TxtWait.Text = "1";
        UpdateCommandPreview();
    }

    private void ApplyMediaPreset_Click(object sender, RoutedEventArgs e)
    {
        // For large media: unbuffered I/O (/J), moderate threads (/MT:4) to avoid disk head thrashing
        ChkDeleteExtra.IsChecked = true;
        ChkSubdirs.IsChecked = true;
        ChkOverwriteNewer.IsChecked = false;
        ChkFatTimes.IsChecked = false;
        ChkUnbuffered.IsChecked = true; // /J
        ChkTbd.IsChecked = true;
        TxtMt.Text = "4"; // /MT:4 prevents disk thrashing on HDDs
        TxtRetries.Text = "1";
        TxtWait.Text = "1";
        UpdateCommandPreview();
    }

    private void ApplyCodePreset_Click(object sender, RoutedEventArgs e)
    {
        // For code repos: higher threads, standard exclusions
        ChkDeleteExtra.IsChecked = true;
        ChkSubdirs.IsChecked = true;
        ChkOverwriteNewer.IsChecked = false;
        ChkFatTimes.IsChecked = true;
        ChkUnbuffered.IsChecked = false;
        ChkTbd.IsChecked = true;
        TxtMt.Text = "12";
        TxtRetries.Text = "1";
        TxtWait.Text = "1";

        var currentXds = TxtXd.Text.Split([' '], StringSplitOptions.RemoveEmptyEntries).ToList();
        var codeExclusions = new[] { "node_modules", ".git", ".next", "bin", "obj", ".vs", "$RECYCLE.BIN" };
        foreach (var ce in codeExclusions)
        {
            if (!currentXds.Contains(ce, StringComparer.OrdinalIgnoreCase))
            {
                currentXds.Add(ce);
            }
        }
        TxtXd.Text = string.Join(" ", currentXds);

        UpdateCommandPreview();
    }

    private void CopyCommand_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(TxtCommandPreview.Text))
        {
            Clipboard.SetText(TxtCommandPreview.Text);
            DarkMessageBox.Show("Command copied to clipboard!", "Notice", MessageBoxButton.OK, MessageBoxImage.Information, this);
        }
    }

    private void BrowseSource_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Select Source Folder" };
        if (dialog.ShowDialog() == true)
        {
            TxtSource.Text = dialog.FolderName;
            if (string.IsNullOrWhiteSpace(TxtName.Text))
            {
                TxtName.Text = System.IO.Path.GetFileName(dialog.FolderName.TrimEnd('\\'));
            }
            UpdateCommandPreview();
        }
    }

    private void BrowseTarget_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Select Target Folder" };
        if (dialog.ShowDialog() == true)
        {
            TxtTarget.Text = dialog.FolderName;
            UpdateCommandPreview();
        }
    }

    private void BrowseLog_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Select Log File Destination",
            Filter = "Log Files (*.log;*.txt)|*.log;*.txt|All Files (*.*)|*.*",
            DefaultExt = ".log"
        };
        if (dialog.ShowDialog() == true)
        {
            TxtLogPath.Text = dialog.FileName;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtSource.Text) || string.IsNullOrWhiteSpace(TxtTarget.Text))
        {
            DarkMessageBox.Show("Source and Target directories are required.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning, this);
            return;
        }

        TaskItem.Name = string.IsNullOrWhiteSpace(TxtName.Text) ? System.IO.Path.GetFileName(TxtSource.Text.TrimEnd('\\')) : TxtName.Text.Trim();
        TaskItem.Source = TxtSource.Text.Trim();
        TaskItem.Target = TxtTarget.Text.Trim();
        TaskItem.CustomLogPath = TxtLogPath.Text.Trim();

        TaskItem.DeleteExtraItems = ChkDeleteExtra.IsChecked ?? true;
        TaskItem.CopySubdirectoriesIncludingEmpty = ChkSubdirs.IsChecked ?? true;
        TaskItem.OverwriteNewerFiles = ChkOverwriteNewer.IsChecked ?? false;
        TaskItem.FatFileTimes = ChkFatTimes.IsChecked ?? true;
        TaskItem.UnbufferedIo = ChkUnbuffered.IsChecked ?? false;
        TaskItem.UseVolumeShadowCopy = ChkVss.IsChecked ?? false;
        TaskItem.WaitForShareHeader = ChkTbd.IsChecked ?? true;

        if (int.TryParse(TxtMt.Text, out var mt)) TaskItem.MultiThreadedCount = mt;
        if (int.TryParse(TxtRetries.Text, out var r)) TaskItem.RetryCount = r;
        if (int.TryParse(TxtWait.Text, out var w)) TaskItem.WaitPerRetrySeconds = w;

        TaskItem.ExcludedDirectories = TxtXd.Text.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).ToList();
        TaskItem.ExcludedFiles = TxtXf.Text.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).ToList();

        TaskItem.CustomRobocopySwitches = TxtCustomSwitches.Text.Trim();

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
