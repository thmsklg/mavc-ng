using System.Windows;
using MavcNg.App.Themes;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace MavcNg.App;

public partial class App : System.Windows.Application
{
    private const string MutexName = "MAVC-NG-SingleInstance";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "MAVC-NG";

    private Mutex? _mutex;
    private WinForms.NotifyIcon? _tray;
    private MainWindow? _window;
    private Drawing.Icon? _trayIcon;

    /// <summary>True only when the user chose Exit from the tray, so closing the window does not quit the app.</summary>
    public static bool IsExiting { get; private set; }

    /// <summary>The chosen mode (follow Windows, dark or light) and accent.</summary>
    public static ThemePalettes.Mode CurrentMode { get; private set; } = ThemePalettes.FollowSystem;

    public static ThemePalettes.Accent CurrentAccent { get; private set; } = ThemePalettes.Green;

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // A second copy was started: tell the user where the running one is, then leave.
            System.Windows.MessageBox.Show("MAVC-NG is already running. Look for its icon in the tray.", "MAVC-NG",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        _window = new MainWindow();
        _window.Show();
        if (e.Args.Contains("--minimized"))
            _window.Hide();

        CreateTray();
    }

    /// <summary>
    /// Sets the mode and accent everywhere at once: brushes, the window and taskbar icon, and the tray icon.
    /// </summary>
    public static void SetTheme(ThemePalettes.Mode mode, ThemePalettes.Accent accent)
    {
        CurrentMode = mode;
        CurrentAccent = accent;
        Refresh();
    }

    private static void Refresh()
    {
        var b = ThemePalettes.Resolve(CurrentMode);
        ThemePalettes.Apply(b, CurrentAccent);
        if (Current is App app)
            app.ApplyIcons(b, CurrentAccent);
    }

    /// <summary>When the mode follows Windows, switching Windows between light and dark updates the app.</summary>
    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General || CurrentMode != ThemePalettes.FollowSystem)
            return;
        Dispatcher.BeginInvoke(Refresh);
    }

    private void ApplyIcons(ThemePalettes.Base b, ThemePalettes.Accent accent)
    {
        var uri = ThemePalettes.IconUri(b, accent);
        if (_window is not null)
            _window.Icon = new System.Windows.Media.Imaging.BitmapImage(uri);

        if (_tray is null)
            return;

        var stream = GetResourceStream(uri)?.Stream;
        if (stream is null)
            return;

        var newIcon = new Drawing.Icon(stream, 32, 32);
        _tray.Icon = newIcon;
        _trayIcon?.Dispose();
        _trayIcon = newIcon;
    }

    private void CreateTray()
    {
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Show", null, (_, _) => Dispatcher.Invoke(() => _window?.ShowFromTray()));

        var autostart = new WinForms.ToolStripMenuItem("Start with Windows")
        {
            Checked = IsAutostartEnabled(),
            CheckOnClick = true,
        };
        autostart.CheckedChanged += (_, _) => SetAutostart(autostart.Checked);
        menu.Items.Add(autostart);

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Dispatcher.Invoke(ExitApp));

        _tray = new WinForms.NotifyIcon
        {
            Text = "MAVC-NG",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(() => _window?.ShowFromTray());
        Refresh();
    }

    private void ExitApp()
    {
        IsExiting = true;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }
        _trayIcon?.Dispose();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    private static bool IsAutostartEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        return key?.GetValue(RunValue) is string;
    }

    private static void SetAutostart(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(RunValue, $"\"{Environment.ProcessPath}\" --minimized");
        else
            key.DeleteValue(RunValue, throwOnMissingValue: false);
    }
}
