using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using RoboCopyGui.Models;
using RoboCopyGui.Services;

namespace RoboCopyGui.Views;

public partial class SettingsWindow : Window
{
    public AppSettings Settings { get; }
    public bool TasksPathChanged { get; private set; }
    public bool RequireXmlImport { get; private set; }
    public string? SelectedXmlPath { get; private set; }

    public SettingsWindow(AppSettings currentSettings)
    {
        InitializeComponent();
        WindowHelper.ConfigureChildDialog(this);
        Settings = currentSettings;

        TxtTasksPath.Text = Settings.TasksFilePath;
        TxtLogsDir.Text = Settings.DefaultLogDirectory;
        TxtMaxHistoryCount.Text = (Settings.MaxLogHistoryCount > 0 ? Settings.MaxLogHistoryCount : 10).ToString();
        SliderScale.Value = Settings.UiFontScale > 0 ? Settings.UiFontScale : 1.0;
        TxtScaleValue.Text = $"{(int)(SliderScale.Value * 100)}%";

        var versionAttr = System.Reflection.Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false).FirstOrDefault() as System.Reflection.AssemblyInformationalVersionAttribute;
        var versionStr = versionAttr?.InformationalVersion ?? "1.0.0";
        // Clean up commit sha if present for display e.g. "1.0.0+sha" -> "v1.0.0"
        var cleanVer = versionStr.Split('+')[0];
        TxtAppVersion.Text = $"v{cleanVer}";
    }

    private void SliderScale_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtScaleValue != null)
        {
            TxtScaleValue.Text = $"{(int)(e.NewValue * 100)}%";
        }
    }

    private void BrowseTasks_Click(object sender, RoutedEventArgs e)
    {
        var sfd = new SaveFileDialog
        {
            Title = "Select tasks.json Location",
            Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*",
            DefaultExt = ".json",
            FileName = "tasks.json"
        };
        if (sfd.ShowDialog() == true)
        {
            TxtTasksPath.Text = sfd.FileName;
        }
    }

    private void OpenTasksFolder_Click(object sender, RoutedEventArgs e)
    {
        var path = TxtTasksPath.Text.Trim();
        var dir = File.Exists(path) ? Path.GetDirectoryName(path) : path;
        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }
        else
        {
            DarkMessageBox.Show("Folder does not exist yet.", "Notice", MessageBoxButton.OK, MessageBoxImage.Information, this);
        }
    }

    private void BrowseLogs_Click(object sender, RoutedEventArgs e)
    {
        var ofd = new OpenFolderDialog { Title = "Select Default Logs Directory" };
        if (ofd.ShowDialog() == true)
        {
            TxtLogsDir.Text = ofd.FolderName;
        }
    }

    private void OpenLogsFolder_Click(object sender, RoutedEventArgs e)
    {
        var dir = TxtLogsDir.Text.Trim();
        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }
        else
        {
            DarkMessageBox.Show("Logs folder does not exist yet.", "Notice", MessageBoxButton.OK, MessageBoxImage.Information, this);
        }
    }

    private void ImportXml_Click(object sender, RoutedEventArgs e)
    {
        var ofd = new OpenFileDialog
        {
            Title = "Select RoboMirror XML to Import",
            Filter = "XML Files (*.xml)|*.xml|All Files (*.*)|*.*"
        };
        if (ofd.ShowDialog() == true)
        {
            RequireXmlImport = true;
            SelectedXmlPath = ofd.FileName;
            DarkMessageBox.Show($"Selected XML for import:\n{ofd.FileName}\n\nClick 'Save Settings' to apply and import.", "Ready to Import", MessageBoxButton.OK, MessageBoxImage.Information, this);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var newTasksPath = TxtTasksPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(newTasksPath))
        {
            DarkMessageBox.Show("Tasks file path cannot be empty.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning, this);
            return;
        }

        if (!newTasksPath.Equals(Settings.TasksFilePath, StringComparison.OrdinalIgnoreCase))
        {
            TasksPathChanged = true;
        }

        if (!int.TryParse(TxtMaxHistoryCount.Text.Trim(), out var maxHistory) || maxHistory < 1 || maxHistory > 100)
        {
            DarkMessageBox.Show("Max backup runs to keep must be a whole number between 1 and 100.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning, this);
            return;
        }

        Settings.TasksFilePath = newTasksPath;
        Settings.DefaultLogDirectory = TxtLogsDir.Text.Trim();
        Settings.MaxLogHistoryCount = maxHistory;
        Settings.UiFontScale = Math.Round(SliderScale.Value, 2);

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
