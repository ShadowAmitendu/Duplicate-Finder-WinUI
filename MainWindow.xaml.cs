using Microsoft.UI.Xaml;
using DupeGuruWinUI.Views;

namespace DupeGuruWinUI;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        AppWindow.SetIcon("Assets/AppIcon.ico");

        // Extend content into title bar and specify custom title bar element
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        // Load and apply theme setting on startup
        var settings = AppSettings.Load();
        var startupTheme = settings.AppTheme switch
        {
            1 => ElementTheme.Light,
            2 => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
        RootGrid.RequestedTheme = startupTheme;

        // Customize caption button styling to match system/theme colors
        UpdateTitleBarTheme(RootGrid.ActualTheme);

        // Navigate the root frame to the main page on startup.
        RootFrame.Navigate(typeof(DupeGuruWinUI.MainPage));
    }

    private void RootGrid_ActualThemeChanged(FrameworkElement sender, object args)
    {
        UpdateTitleBarTheme(sender.ActualTheme);
    }

    private void UpdateTitleBarTheme(ElementTheme theme)
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);

        if (appWindow != null && Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
        {
            var titleBar = appWindow.TitleBar;
            bool isDark = theme == ElementTheme.Dark || (theme == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark);

            titleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;

            if (isDark)
            {
                titleBar.ButtonForegroundColor = Microsoft.UI.Colors.White;
                titleBar.ButtonInactiveForegroundColor = Microsoft.UI.Colors.Gray;
                titleBar.ButtonHoverBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(20, 255, 255, 255);
                titleBar.ButtonHoverForegroundColor = Microsoft.UI.Colors.White;
                titleBar.ButtonPressedBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(40, 255, 255, 255);
                titleBar.ButtonPressedForegroundColor = Microsoft.UI.Colors.White;
            }
            else
            {
                titleBar.ButtonForegroundColor = Microsoft.UI.Colors.Black;
                titleBar.ButtonInactiveForegroundColor = Microsoft.UI.Colors.DarkGray;
                titleBar.ButtonHoverBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(15, 0, 0, 0);
                titleBar.ButtonHoverForegroundColor = Microsoft.UI.Colors.Black;
                titleBar.ButtonPressedBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(30, 0, 0, 0);
                titleBar.ButtonPressedForegroundColor = Microsoft.UI.Colors.Black;
            }
        }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (RootFrame.CurrentSourcePageType == typeof(SettingsPage))
        {
            if (RootFrame.CanGoBack)
            {
                RootFrame.GoBack();
            }
        }
        else
        {
            RootFrame.Navigate(typeof(SettingsPage));
        }
    }
}
