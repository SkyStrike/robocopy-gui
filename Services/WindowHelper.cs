using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RoboCopyGui.Services;

public static class WindowHelper
{
    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    public static void EnableImmersiveDarkMode(Window window)
    {
        if (window.IsLoaded)
        {
            ApplyDarkTitleBar(window);
        }
        else
        {
            window.SourceInitialized += (s, e) => ApplyDarkTitleBar(window);
        }
    }

    private static void ApplyDarkTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        int useDarkMode = 1;
        // Try Windows 10 20H1+ and Windows 11 attribute first
        if (DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDarkMode, sizeof(int)) != 0)
        {
            // Fallback for earlier Windows 10 builds (1809 - 1909)
            DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDarkMode, sizeof(int));
        }
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_DLGMODALFRAME = 0x0001;
    private const int SWP_NOSIZE = 0x0001;
    private const int SWP_NOMOVE = 0x0002;
    private const int SWP_NOZORDER = 0x0004;
    private const int SWP_FRAMECHANGED = 0x0020;
    private const int WM_SETICON = 0x0080;
    private const int ICON_SMALL = 0;
    private const int ICON_BIG = 1;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr hwndInsertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    public static void RemoveTitleBarIcon(Window window)
    {
        if (window.IsLoaded)
        {
            ApplyRemoveIcon(window);
        }
        else
        {
            window.SourceInitialized += (s, e) => ApplyRemoveIcon(window);
        }
    }

    private static void ApplyRemoveIcon(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        // Clear icons via WM_SETICON
        SendMessage(handle, WM_SETICON, new IntPtr(ICON_SMALL), IntPtr.Zero);
        SendMessage(handle, WM_SETICON, new IntPtr(ICON_BIG), IntPtr.Zero);

        // Add WS_EX_DLGMODALFRAME which instructs Windows DWM not to display an icon on the title bar
        int extendedStyle = GetWindowLong(handle, GWL_EXSTYLE);
        SetWindowLong(handle, GWL_EXSTYLE, extendedStyle | WS_EX_DLGMODALFRAME);

        // Update the window frame to take effect
        SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);
    }

    public static void ConfigureChildDialog(Window dialog, Window? owner = null, double? scale = null)
    {
        dialog.Owner = owner ?? Application.Current.MainWindow;
        dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        dialog.ShowInTaskbar = false;
        EnableImmersiveDarkMode(dialog);
        RemoveTitleBarIcon(dialog);

        // Retrieve current UI font scale from MainViewModel if not explicitly passed
        double effectiveScale = scale ?? 1.0;
        if (!scale.HasValue && Application.Current.MainWindow?.DataContext is RoboCopyGui.ViewModels.MainViewModel vm)
        {
            effectiveScale = vm.UiFontScale > 0 ? vm.UiFontScale : 1.0;
        }

        if (effectiveScale != 1.0 && dialog.Content is FrameworkElement rootElement)
        {
            rootElement.LayoutTransform = new System.Windows.Media.ScaleTransform(effectiveScale, effectiveScale);
            // Also scale dialog window bounds proportionally so contents aren't clipped
            if (dialog.Width > 0 && !double.IsNaN(dialog.Width))
            {
                dialog.Width *= effectiveScale;
            }
            if (dialog.Height > 0 && !double.IsNaN(dialog.Height))
            {
                dialog.Height *= effectiveScale;
            }
        }
    }
}
