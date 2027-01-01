using HouseStyle.Controls;
using System.Windows;
using HouseStyle.Themes;
using MavcNg.App.Themes;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace MavcNg.App;

public partial class App : System.Windows.Application
{
    private const string MutexBase = "MAVC-NG-SingleInstance";
    private const string ShowEventBase = "MAVC-NG-Show";

    /// <summary>
    /// True for a development copy: started with <c>--dev</c>, or run from a build folder of the project. It has its own
    /// settings file, its own single-instance lock and its own tray icon, so it runs next to the installed MAVC-NG without
    /// touching its settings, and it never changes the Windows autostart entry.
    /// </summary>
    public static bool IsDev { get; private set; }

    /// <summary>
    /// The first time a development copy starts, it begins with a copy of the real settings, so it shows the same knobs and
    /// targets. After that it keeps its own file. The real file is only read, never changed.
    /// </summary>
    internal static void SeedDevConfig()
    {
        try
        {
            if (System.IO.File.Exists(DevConfigPath) || !System.IO.File.Exists(MavcNg.Core.Config.AppConfig.DefaultPath)) return;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(DevConfigPath)!);
            System.IO.File.Copy(MavcNg.Core.Config.AppConfig.DefaultPath, DevConfigPath);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            // Not fatal: the dev copy then starts with the defaults.
        }
    }

    private static string MutexName => IsDev ? MutexBase + "-dev" : MutexBase;
    private static string ShowEventName => IsDev ? ShowEventBase + "-dev" : ShowEventBase;

    /// <summary>The settings file of a development copy: config-dev.json, next to the real config.json in the same folder.</summary>
    public static string DevConfigPath => System.IO.Path.Combine(
        System.IO.Path.GetDirectoryName(MavcNg.Core.Config.AppConfig.DefaultPath)!, "config-dev.json");
    private EventWaitHandle? _showEvent;
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "MAVC-NG";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private WinForms.NotifyIcon? _tray;
    private MainWindow? _window;
    private Drawing.Icon? _trayIcon;

    /// <summary>True only when the user chose Exit from the tray, so closing the window does not quit the app.</summary>
    public static bool IsExiting { get; private set; }

    /// <summary>True in a test run (the startup check or the overlay test): nothing then talks to the internet.</summary>
    public static bool IsTestRun { get; private set; }

    /// <summary>Quits the program for good, as the tray menu's Exit does. The updater uses it before it swaps the files.</summary>
    public static void ExitForUpdate() => (Current as App)?.ExitApp();

    /// <summary>
    /// Closing the window of a development copy quits it, so the terminal that started it is free again.
    /// The normal app goes to the tray instead.
    /// </summary>
    public static void ExitIfDev()
    {
        if (IsDev) (Current as App)?.ExitApp();
    }

    /// <summary>The chosen mode (follow Windows, dark or light) and accent.</summary>
    public static ThemePalettes.Mode CurrentMode { get; private set; } = ThemePalettes.FollowSystem;

    public static ThemePalettes.Accent CurrentAccent { get; private set; } = ThemePalettes.Green;

    public static Themes.Logo CurrentLogo { get; private set; } = Themes.Logo.Knob;

    /// <summary>
    /// An unexpected error goes to the log (%LOCALAPPDATA%\MAVC-NG\mixer.log). Once the window is up the app keeps
    /// running, so the knobs and hotkeys keep working; an error while starting still ends it, so it never hangs on
    /// invisibly without a window.
    /// </summary>
    private void WatchForErrors()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            bool running = _window is { IsLoaded: true };
            Services.MixerLog.Throttled("error-ui", $"error{(running ? " (kept running)" : " while starting")}: {args.Exception}", TimeSpan.FromSeconds(10));
            args.Handled = running;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Services.MixerLog.Throttled("error-fatal", $"fatal error: {args.ExceptionObject}", TimeSpan.Zero);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Services.MixerLog.Throttled("error-task", $"background error: {args.Exception}", TimeSpan.FromSeconds(10));
            args.SetObserved();
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        IsTestRun = e.Args.Contains("--startup-check") || e.Args.Contains("--overlay-test");
        string baseFolder = AppContext.BaseDirectory;
        IsDev = e.Args.Contains("--dev")
            || baseFolder.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase) || baseFolder.Contains(@"\bin\Release\", StringComparison.OrdinalIgnoreCase);
        if (e.Args.Length >= 2 && e.Args[0] == "--overlay-test")
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            OverlayTest.Run(this, e.Args[1]);
            return;
        }

        // --startup-check <file>: start normally, write the milliseconds until the window is drawn, and exit.
        // Used by the tests to catch a slow start. It runs beside an installed copy, so it skips the single-instance lock.
        int check = Array.IndexOf(e.Args, "--startup-check");
        string? startupReport = check >= 0 && check + 1 < e.Args.Length ? e.Args[check + 1] : null;

        _mutex = new Mutex(initiallyOwned: startupReport is null, startupReport is null ? MutexName : MutexName + "-check", out bool createdNew);
        _ownsMutex = createdNew && startupReport is null;
        if (!createdNew && startupReport is null)
        {
            // A second copy was started: ask the running one to show its window, then leave quietly.
            try
            {
                using var show = EventWaitHandle.OpenExisting(ShowEventName);
                show.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                Dialog.Tell(null, "MAVC-NG is already running", "Look for its icon in the tray.");
            }
            Shutdown();
            return;
        }

        // Listen for a second launch, which asks this copy to come to the front.
        if (startupReport is null)
        {
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            var listener = new Thread(() =>
            {
                while (_showEvent.WaitOne())
                    Dispatcher.BeginInvoke(() => _window?.ShowFromTray());
            })
            { IsBackground = true, Name = "SecondLaunchListener" };
            listener.Start();
        }

        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        WatchForErrors();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SmoothScroll.Register();
        HouseStyle.Controls.SliderWheel.Register();

        // --config <file> uses another config file, so development never touches the real settings.
        int configArg = Array.IndexOf(e.Args, "--config");
        string? configPath = configArg >= 0 && configArg + 1 < e.Args.Length ? e.Args[configArg + 1] : null;
        if (configPath is null && IsDev) SeedDevConfig();
        _window = new MainWindow(configPath ?? (IsDev ? DevConfigPath : null));
        if (startupReport is not null)
        {
            KeepOutOfTheWay(_window);
            _window.ContentRendered += (_, _) =>
            {
                double ms = (DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds;
                System.IO.File.WriteAllText(startupReport, ms.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
                ExitApp();
            };
        }
        _window.Show();
        if (e.Args.Contains("--minimized"))
            _window.Hide();

        CreateTray();
        if (!IsDev && !IsTestRun) Services.InstalledEntry.Refresh();
    }

    /// <summary>
    /// For the tests: the window starts and is drawn as always, but nobody sees it on any screen and it leaves the
    /// keyboard focus where it is, so someone can go on working meanwhile.
    /// </summary>
    private static void KeepOutOfTheWay(Window window)
    {
        const int cloak = 13;   // DWMWA_CLOAK: drawn, but not shown
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.SourceInitialized += (_, _) =>
        {
            int on = 1;
            _ = DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(window).Handle, cloak, ref on, sizeof(int));
        };
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    /// <summary>
    /// Sets the mode and accent everywhere at once: brushes, the window and taskbar icon, and the tray icon.
    /// </summary>
    public static void SetTheme(ThemePalettes.Mode mode, ThemePalettes.Accent accent)
    {
        CurrentMode = mode;
        CurrentAccent = accent;
        Refresh();
    }

    /// <summary>Sets the logo of the window, the taskbar and the tray.</summary>
    public static void SetLogo(Themes.Logo logo)
    {
        CurrentLogo = logo;
        (Current as App)?.ApplyIcons(ThemePalettes.Resolve(CurrentMode), CurrentAccent);
    }

    /// <summary>Sets how the parts look: corners, sizes, edges. The colours stay.</summary>
    public static void SetStyle(StyleChoice choice)
    {
        ThemeStyles.Apply(choice.Style.Name, choice.Changes);
        // The coloured edge of a target lies inside its bubble's 1 px border, so its corners are that much smaller.
        double inner = ((CornerRadius)Current.Resources["RadiusControl"]).TopLeft - 1;
        Current.Resources["RadiusTargetEdge"] = new CornerRadius(inner, 0, 0, inner);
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
        // Light or dark follows Windows when the mode is System; the accent follows it when the accent is Windows.
        bool followsAccent = CurrentAccent.Name == ThemePalettes.Windows.Name;
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color)
            || (CurrentMode != ThemePalettes.FollowSystem && !followsAccent))
            return;
        Dispatcher.BeginInvoke(() =>
        {
            if (followsAccent) CurrentAccent = ThemePalettes.Windows;
            Refresh();
        });
    }

    private void ApplyIcons(ThemePalettes.Base b, ThemePalettes.Accent accent)
    {
        var uri = ThemePalettes.IconUri(CurrentLogo, b, accent);
        if (_window is not null)
            _window.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(uri);   // a frame brings every size in the file, so Windows gets the one it needs

        if (_tray is null)
            return;

        var stream = GetResourceStream(uri)?.Stream;
        if (stream is null)
            return;

        var newIcon = new Drawing.Icon(stream, WinForms.SystemInformation.SmallIconSize);
        _tray.Icon = newIcon;
        _trayIcon?.Dispose();
        _trayIcon = newIcon;
    }

    private void CreateTray()
    {
        WinForms.ToolStripManager.Renderer = new TrayMenuRenderer();
        var menu = new WinForms.ContextMenuStrip();
        TrayMenuRenderer.Style(menu);
        menu.Items.Add("Show", null, (_, _) => Dispatcher.Invoke(() => _window?.ShowFromTray()));
        // Presets: one tick per preset. A ticked preset's hotkey is active; an unticked one is kept but silent.
        var presetsMenu = new WinForms.ToolStripMenuItem("Presets");
        presetsMenu.DropDownOpening += (_, _) => RebuildPresetsMenu(presetsMenu);
        menu.Items.Add(presetsMenu);
        // Microphones: one tick per microphone that is being played through the speakers, to test it. A click toggles it.
        var micsMenu = new WinForms.ToolStripMenuItem("Microphones");
        micsMenu.DropDownOpening += (_, _) => RebuildMicrophonesMenu(micsMenu);
        menu.Items.Add(micsMenu);

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Dispatcher.Invoke(AskAndExit));

        _tray = new WinForms.NotifyIcon
        {
            Text = IsDev ? "MAVC-NG (dev)" : "MAVC-NG",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(() => _window?.ShowFromTray());
        Refresh();
    }

    /// <summary>Fills the tray Presets submenu from the presets currently in the window.</summary>
    private void RebuildPresetsMenu(WinForms.ToolStripMenuItem item)
    {
        TrayMenuRenderer.Style(item.DropDown);
        item.DropDownItems.Clear();
        var presets = _window?.Presets ?? Array.Empty<ViewModels.PresetViewModel>();
        if (presets.Count == 0)
        {
            item.DropDownItems.Add(new WinForms.ToolStripMenuItem("No presets yet") { Enabled = false });
            return;
        }
        foreach (ViewModels.PresetViewModel preset in presets)
        {
            var entry = new WinForms.ToolStripMenuItem(preset.Name) { Checked = preset.Enabled, CheckOnClick = true };
            entry.CheckedChanged += (_, _) => Dispatcher.Invoke(() => _window?.SetPresetEnabled(preset, entry.Checked));
            item.DropDownItems.Add(entry);
        }
    }

    /// <summary>Fills the tray Microphones submenu with every connected microphone; a tick means it is playing.</summary>
    private void RebuildMicrophonesMenu(WinForms.ToolStripMenuItem item)
    {
        TrayMenuRenderer.Style(item.DropDown);
        item.DropDownItems.Clear();
        var mics = _window?.MicrophoneList() ?? Array.Empty<MavcNg.Audio.MicInfo>();
        if (mics.Count == 0)
        {
            item.DropDownItems.Add(new WinForms.ToolStripMenuItem("No microphone is connected") { Enabled = false });
            return;
        }
        foreach (MavcNg.Audio.MicInfo mic in mics)
        {
            var entry = new WinForms.ToolStripMenuItem(mic.Name) { Checked = _window!.MicrophoneIsListening(mic.Id) };
            entry.Click += (_, _) => Dispatcher.Invoke(() => _window?.ToggleMicrophone(mic.Id));
            item.DropDownItems.Add(entry);
        }
        item.DropDownItems.Add(new WinForms.ToolStripSeparator());
        item.DropDownItems.Add(new WinForms.ToolStripMenuItem("Use headphones to avoid feedback") { Enabled = false });
    }

    /// <summary>The tray menu's Exit: unsaved changes come first, and Cancel keeps the app running.</summary>
    private void AskAndExit()
    {
        if (_window?.SettleChanges() != false) ExitApp();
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
        // Only the running copy owns the lock. A second copy that just hands over to it must not release it,
        // or it crashes on the way out.
        if (_ownsMutex) _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    public static bool IsAutostartEnabled()
    {
        if (IsDev) return false;   // a development copy never owns the autostart entry
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        return key?.GetValue(RunValue) is string;
    }

    public static void SetAutostart(bool enabled)
    {
        if (IsDev) return;
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(RunValue, $"\"{Environment.ProcessPath}\" --minimized");
        else
            key.DeleteValue(RunValue, throwOnMissingValue: false);
    }
}
