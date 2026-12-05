using ManualForge.Services;
using ManualForge.Views;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace ManualForge;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Title = "ManualForge";
        TrySetWindowIcon();
        RootFrame.Navigate(typeof(ProjectsPage));
    }

    private void TrySetWindowIcon()
    {
        try
        {
            string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "ManualForge.ico");
            if (!File.Exists(iconPath))
            {
                return;
            }

            nint hwnd = WindowNative.GetWindowHandle(this);
            WindowId windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
            AppWindow appWindow = AppWindow.GetFromWindowId(windowId);

            appWindow.SetIcon(iconPath);
        }
        catch
        {
            // Keep startup resilient if icon isn't present yet
        }
    }
}
