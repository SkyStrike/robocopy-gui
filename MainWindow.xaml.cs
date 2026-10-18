using System.Windows;
using System.Windows.Controls;
using RoboCopyGui.ViewModels;

namespace RoboCopyGui;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        RoboCopyGui.Services.WindowHelper.EnableImmersiveDarkMode(this);
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            await vm.InitializeAsync();

            if (vm.Settings.WindowWidth > 200 && vm.Settings.WindowHeight > 200)
            {
                Width = vm.Settings.WindowWidth;
                Height = vm.Settings.WindowHeight;

                // Center on the primary screen when restored
                var workArea = SystemParameters.WorkArea;
                Left = (workArea.Width - Width) / 2 + workArea.Left;
                Top = (workArea.Height - Height) / 2 + workArea.Top;
            }

            if (vm.Settings.IsMaximized)
            {
                WindowState = WindowState.Maximized;
            }
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);

        if (DataContext is MainViewModel vm)
        {
            bool isMaximized = WindowState == WindowState.Maximized;
            double w = isMaximized ? RestoreBounds.Width : Width;
            double h = isMaximized ? RestoreBounds.Height : Height;

            if (w > 200 && h > 200)
            {
                _ = vm.SaveWindowDimensionsAsync(w, h, isMaximized);
            }
        }
    }

    private void DataGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        // Prevent double clicking on checkbox column, scrollbars, or headers from triggering edit
        if (e.OriginalSource is FrameworkElement fe && fe.DataContext is TaskItemViewModel taskVm)
        {
            if (DataContext is MainViewModel vm && vm.EditTaskCommand.CanExecute(null))
            {
                vm.SelectedTask = taskVm;
                vm.EditTaskCommand.Execute(null);
            }
        }
    }

    private void GridTasks_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Delete)
        {
            if (DataContext is MainViewModel vm && vm.DeleteTaskCommand.CanExecute(GridTasks.SelectedItems))
            {
                vm.DeleteTaskCommand.Execute(GridTasks.SelectedItems);
                e.Handled = true;
            }
        }
    }

    private void ConsoleTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox tb)
        {
            tb.CaretIndex = tb.Text.Length;
            tb.ScrollToEnd();
        }
    }
}