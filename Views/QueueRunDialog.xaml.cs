using System.Windows;
using RoboCopyGui.ViewModels;
using RoboCopyGui.Services;

namespace RoboCopyGui.Views;

public enum QueueExecutionMode
{
    Direct,
    InteractiveDryRun,
    BulkDryRunOnly
}

public partial class QueueRunDialog : Window
{
    public QueueExecutionMode SelectedMode { get; private set; } = QueueExecutionMode.Direct;

    public QueueRunDialog(List<TaskItemViewModel> tasks)
    {
        InitializeComponent();
        WindowHelper.ConfigureChildDialog(this);

        TxtQueueDescription.Text = $"Select execution mode for the {tasks.Count} queued backup task(s):";
        ListTasks.ItemsSource = tasks;
    }

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        if (RbDryRunInteractive.IsChecked == true)
        {
            SelectedMode = QueueExecutionMode.InteractiveDryRun;
        }
        else if (RbDryRunAllOnly.IsChecked == true)
        {
            SelectedMode = QueueExecutionMode.BulkDryRunOnly;
        }
        else
        {
            SelectedMode = QueueExecutionMode.Direct;
        }

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
