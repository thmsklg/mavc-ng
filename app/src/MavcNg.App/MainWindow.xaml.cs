using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using MavcNg.App.ViewModels;
using MavcNg.Core.Knobs;

namespace MavcNg.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly OverlayWindow _overlay;

    public MainWindow(string? configPath = null)
    {
        InitializeComponent();
        _viewModel = new MainViewModel(Dispatcher, configPath);
        DataContext = _viewModel;
        _calibration = new CalibrationView(_viewModel);
        _calibration.CloseRequested += GoHome;
        CalibrationPage.Children.Add(_calibration);
        _viewModel.CalibrationRequested += (_, knob) => OpenCalibration(knob);
        _viewModel.AppsRefreshed += (_, _) => Dropdown.Rebuild();

        _overlay = new OverlayWindow();
        _overlay.Clicked += () => ShowFromTray();
        _viewModel.LevelShown += (_, e) =>
        {
            if (!_viewModel.ShowOverlay) return;
            ShowOverlay(e.Knob, e.Level, _viewModel.OverlayHideSeconds);
        };

        _viewModel.PropertyChanged += OnViewModelChanged;
        ApplySidebar();
        ApplyScale();
        Loaded += (_, _) => FitToContent();
        Closing += OnClosing;
        Deactivated += (_, _) => Dropdown.Close();
        PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject origin && !IsWithin<System.Windows.Controls.ListBoxItem>(origin)) UnselectAllTargets();
        };
        // Escape always leads home: it closes a dropdown, clears the target selection, and leaves settings or presets.
        // It runs after the focused control, so a box that uses Escape itself (the hotkey box, a value box) keeps it.
        // The mouse's back button does the same: it closes a popup first, otherwise it leads home.
        PreviewMouseDown += (_, e) =>
        {
            if (e.ChangedButton != System.Windows.Input.MouseButton.XButton1) return;
            if (_knobPopup is { IsOpen: true }) _knobPopup.IsOpen = false;
            else GoHome();
            e.Handled = true;
        };
        KeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Escape) return;
            GoHome();
            e.Handled = true;
        };
        SourceInitialized += (_, _) =>
        {
            _hotkeys = new HotkeyHost(this, RunPreset);
            RegisterHotkeys();
        };
        _viewModel.HotkeysChanged += (_, _) => RegisterHotkeys();
        PreviewMouseLeftButtonDown += (_, e) =>
        {
            // A click anywhere outside the box being typed in takes focus away, which applies the typed value.
            if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox box && e.OriginalSource is DependencyObject origin && !IsInside(origin, box))
                System.Windows.Input.Keyboard.ClearFocus();
        };
        Closed += (_, _) =>
        {
            _overlay.Close();
            _hotkeys?.Dispose();
            _viewModel.Dispose();
        };
    }

    /// <summary>
    /// Opens at the size the cards need, and never smaller than that. The window can still be made bigger.
    /// The settings view is not counted, so it scrolls instead of forcing a bigger window.
    /// </summary>
    /// <summary>
    /// Sizes the window to the knobs: as small as possible while every knob, target and button is shown, in the
    /// current layout and with the sidebar as it is now. At startup it only makes sure the window is big enough.
    /// </summary>
    private void FitToContent(bool smallest = false)
    {
        if (Content is not FrameworkElement content) return;
        GoHome();
        UpdateLayout();
        double chromeW = ActualWidth - content.ActualWidth;
        double chromeH = ActualHeight - content.ActualHeight;
        int knobs = Math.Max(1, _viewModel.Knobs.Count);

        // The width the cards need. Columns: 160 px per card and the "+" after them.
        // Rows: name, slider, targets (two to a line at most, so no row grows taller than two lines), Add target.
        double cardsWidth;
        if (_viewModel.RowsLayout)
        {
            int mostTargets = _viewModel.Knobs.Count == 0 ? 1 : _viewModel.Knobs.Max(k => k.Chosen.Count);
            int columns = Math.Clamp((mostTargets + 1) / 2, 1, 4);
            cardsWidth = 18 + 18 + 27 + 170 + 200 + columns * 156 + 130;
        }
        else
        {
            cardsWidth = 12 + knobs * 160 + 48;
        }

        // The height they need at that width, and the sidebar's own height.
        CardsView.Measure(new System.Windows.Size(cardsWidth, double.PositiveInfinity));
        Sidebar.Measure(new System.Windows.Size(SidebarColumn.ActualWidth, double.PositiveInfinity));
        double height = Math.Max(CardsView.DesiredSize.Height, Sidebar.DesiredSize.Height + 12);
        double width = SidebarColumn.ActualWidth + cardsWidth;

        var area = SystemParameters.WorkArea;
        SizeToContent = SizeToContent.Manual;
        if (smallest)
        {
            Width = Math.Min(area.Width, width + chromeW);
            Height = Math.Min(area.Height, height + chromeH);
            // Keep it on screen where it is.
            // The estimate can come out a few pixels short. Grow by whatever still scrolls, until nothing does.
            for (int i = 0; i < 4; i++)
            {
                UpdateLayout();
                var scroller = VisualChildren<System.Windows.Controls.ScrollViewer>(CardsView).FirstOrDefault();
                if (scroller is null) break;
                double moreH = Math.Ceiling(scroller.ScrollableHeight), moreW = Math.Ceiling(scroller.ScrollableWidth);
                if (moreH <= 0 && moreW <= 0) break;
                Height = Math.Min(area.Height, Height + moreH);
                Width = Math.Min(area.Width, Width + moreW);
            }
            Left = Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - Width));
            Top = Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - Height));
            return;
        }

        Width = Math.Min(area.Width, Math.Max(960, width + chromeW));
        Height = Math.Min(area.Height, Math.Max(560, height + chromeH));
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top + 60;
    }

    private void Fit_Click(object sender, RoutedEventArgs e) => FitToContent(smallest: true);

    private void Sidebar_Click(object sender, RoutedEventArgs e) => _viewModel.SidebarExpanded = !_viewModel.SidebarExpanded;

    /// <summary>Icons only (42 px), or icons with their names.</summary>
    private void ApplySidebar()
    {
        SidebarColumn.Width = new GridLength(_viewModel.SidebarExpanded ? 150 : 42);
        ApplyMinWidth();
    }

    /// <summary>
    /// The narrowest the window may get. In the rows layout that is the width a row needs
    /// (card padding, name, slider, a label and Add target), so nothing is cut off; the columns layout can be much narrower.
    /// </summary>
    private void ApplyMinWidth()
    {
        double sidebar = _viewModel.SidebarExpanded ? 150 : 42;
        double scale = _viewModel.UiScale / 100.0;
        MinWidth = _viewModel.RowsLayout ? (sidebar + 640) * scale : 420;
    }

    /// <summary>Shows the overlay for about a second after an overlay setting changes, so you can see the result.</summary>
    private void FlashOverlay()
    {
        if (_viewModel.Knobs.Count == 0) return;
        ShowOverlay(0, _viewModel.Knobs[0].Level, 1.0);
    }

    /// <summary>Shows the knob that moved, or every knob with that one highlighted, as set on the Overlay page.</summary>
    private void ShowOverlay(int knob, int level, double hideSeconds)
    {
        var look = new OverlayLook(_viewModel.OverlayStyle, _viewModel.OverlayNeedle, _viewModel.OverlayNumber, _viewModel.OverlayIndicator,
            _viewModel.OverlayName, _viewModel.OverlayBackground, _viewModel.OverlayScale / 100.0, _viewModel.OverlayOpacity);
        var knobs = _viewModel.Knobs;
        if (_viewModel.OverlayShowAll && knobs.Count > 1)
        {
            var all = knobs.Select((k, i) => new OverlayKnob(i + 1, k.LongTitle, i == knob ? level : k.Level)).ToList();
            _overlay.ShowKnobs(all, knob, look, _viewModel.OverlayX, _viewModel.OverlayY, hideSeconds, _viewModel.OverlayClickable);
        }
        else
            _overlay.ShowLevel(new OverlayKnob(knob + 1, knob < knobs.Count ? knobs[knob].LongTitle : null, level), look,
                _viewModel.OverlayX, _viewModel.OverlayY, hideSeconds, _viewModel.OverlayClickable);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SettingsOpen))
            ShowSettings(_viewModel.SettingsOpen);
        if (e.PropertyName is { } name && name.StartsWith("Overlay", StringComparison.Ordinal) && name != nameof(MainViewModel.OverlayClickable))
            FlashOverlay();
        if (e.PropertyName == nameof(MainViewModel.Connected))
            PlayPlug(_viewModel.Connected);
        if (e.PropertyName == nameof(MainViewModel.SidebarExpanded))
            ApplySidebar();
        if (e.PropertyName == nameof(MainViewModel.UiScale))
            ApplyScale();
        if (e.PropertyName is nameof(MainViewModel.UiScale) or nameof(MainViewModel.RowsLayout))
            ApplyMinWidth();
    }

    /// <summary>Scales everything inside the window; the window itself keeps its size.</summary>
    private void ApplyScale()
    {
        if (Content is FrameworkElement root)
            root.LayoutTransform = new System.Windows.Media.ScaleTransform(_viewModel.UiScale / 100.0, _viewModel.UiScale / 100.0);
    }

    private static bool IsInside(DependencyObject start, DependencyObject container)
    {
        for (DependencyObject? d = start; d is not null; d = System.Windows.Media.VisualTreeHelper.GetParent(d))
            if (ReferenceEquals(d, container)) return true;
        return false;
    }

    /// <summary>Clears the selection in every target list.</summary>
    private void UnselectAllTargets()
    {
        foreach (System.Windows.Controls.ListBox list in VisualChildren<System.Windows.Controls.ListBox>(CardsView))
            list.UnselectAll();
    }

    private static bool IsWithin<T>(DependencyObject start) where T : DependencyObject
    {
        for (DependencyObject? d = start; d is not null; d = System.Windows.Media.VisualTreeHelper.GetParent(d))
            if (d is T) return true;
        return false;
    }

    private static IEnumerable<T> VisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (T nested in VisualChildren<T>(child)) yield return nested;
        }
    }

    private readonly DateTime _startedAt = DateTime.UtcNow;

    /// <summary>
    /// The plug slides in when the board connects and out when it disconnects. Nothing plays for the
    /// state the app starts in, so a board that is already plugged in does not animate.
    /// </summary>
    private void PlayPlug(bool connected)
    {
        const double Out = -18;   // the plug's place above the socket, outside the clipped icon
        if (DateTime.UtcNow - _startedAt < TimeSpan.FromSeconds(3))
        {
            PlugMove.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, null);
            PlugGroup.BeginAnimation(UIElement.OpacityProperty, null);
            PlugSeam.BeginAnimation(UIElement.OpacityProperty, null);
            PlugMove.Y = connected ? 0 : Out;
            PlugGroup.Opacity = connected ? 1 : 0;
            PlugSeam.Opacity = connected ? 1 : 0;
            return;
        }

        static System.Windows.Media.Animation.DoubleAnimation Anim(double from, double to, int ms, int delay = 0,
            System.Windows.Media.Animation.EasingMode? ease = null) => new(from, to, TimeSpan.FromMilliseconds(ms))
            {
                BeginTime = TimeSpan.FromMilliseconds(delay),
                FillBehavior = System.Windows.Media.Animation.FillBehavior.HoldEnd,
                EasingFunction = ease is { } mode ? new System.Windows.Media.Animation.QuadraticEase { EasingMode = mode } : null,
            };

        if (connected)
        {
            // Plugging in: the plug appears at the top, speeds up into the socket, and stops flush. Then the seam lights.
            PlugGroup.BeginAnimation(UIElement.OpacityProperty, Anim(0, 1, 120));
            PlugMove.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, Anim(Out, 0, 420, 0, System.Windows.Media.Animation.EasingMode.EaseIn));
            PlugSeam.BeginAnimation(UIElement.OpacityProperty, Anim(0, 1, 200, 420));
        }
        else
        {
            // Unplugging: the seam goes dark, then the plug pulls out upward and fades.
            PlugSeam.BeginAnimation(UIElement.OpacityProperty, Anim(1, 0, 100));
            PlugMove.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, Anim(0, Out, 380, 80, System.Windows.Media.Animation.EasingMode.EaseOut));
            PlugGroup.BeginAnimation(UIElement.OpacityProperty, Anim(1, 0, 160, 300));
        }
    }

    /// <summary>Switches the main area between the knob cards and the settings.</summary>
    private void ShowSettings(bool open)
    {
        CardsView.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        if (open) PresetsView.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open) CalibrationPage.Visibility = Visibility.Collapsed;
        if (open) ShowSection("general");
        MarkView();
    }

    /// <summary>Marks the sidebar button of the view being shown: home, presets, calibrate or settings.</summary>
    private void MarkView()
    {
        bool calibrating = CalibrationPage.Visibility == Visibility.Visible;
        NavState.SetIsSelected(HomeButton, CardsView.Visibility == Visibility.Visible && !calibrating);
        NavState.SetIsSelected(PresetsButton, PresetsView.Visibility == Visibility.Visible && !calibrating);
        NavState.SetIsSelected(SettingsButton, SettingsView.Visibility == Visibility.Visible && !calibrating);
        NavState.SetIsSelected(CalibrateButton, calibrating);
    }

    private void Home_Click(object sender, RoutedEventArgs e) => GoHome();

    /// <summary>
    /// The small settings of one knob, under its gear: whether the knob box moves it, its direction, where the
    /// potentiometer is now, and a way to calibrate it.
    /// </summary>
    private System.Windows.Controls.Primitives.Popup? _knobPopup;
    private readonly CalibrationView _calibration;

    private void KnobSettings_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: KnobViewModel knob } anchor) return;
        System.Windows.Controls.Primitives.ToggleButton Switch(string text, string path)
        {
            var toggle = new System.Windows.Controls.Primitives.ToggleButton { Content = text, Style = (Style)FindResource("Switch"), Margin = new Thickness(0, 0, 0, 10) };
            toggle.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,
                new System.Windows.Data.Binding(path) { Source = knob, Mode = System.Windows.Data.BindingMode.TwoWay });
            return toggle;
        }
        var live = new System.Windows.Controls.TextBlock { Foreground = (System.Windows.Media.Brush)FindResource("BrushMuted"), Margin = new Thickness(0, 0, 0, 10) };
        live.SetBinding(System.Windows.Controls.TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(KnobViewModel.HardwareText)) { Source = knob, StringFormat = "Knob box now: {0}" });
        var calibrate = new System.Windows.Controls.Button { Content = "Calibrate this knob", Margin = new Thickness(0, 0, 8, 0) };
        var remove = new System.Windows.Controls.Button { Content = "Remove knob", Style = (Style)FindResource("DangerButton"), IsEnabled = _viewModel.Knobs.Count > 1 };
        var popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = anchor,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = new System.Windows.Controls.Border
            {
                Background = (System.Windows.Media.Brush)FindResource("BrushRaised"),
                BorderBrush = (System.Windows.Media.Brush)FindResource("BrushLine"),
                BorderThickness = new Thickness(1),
                CornerRadius = (CornerRadius)FindResource("RadiusPopup"),
                Padding = new Thickness(14, 12, 14, 12),
                // The popup would inherit the gear's icon font; text needs the window's font.
                Child = new System.Windows.Controls.StackPanel
                {
                    Children =
                    {
                        new System.Windows.Controls.TextBlock { Text = knob.LongTitle, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10), Foreground = (System.Windows.Media.Brush)FindResource("BrushText") },
                        Switch("Follow the knob box (off: only the slider and presets change it)", nameof(KnobViewModel.UseHardware)),
                        Switch("Reverse direction", nameof(KnobViewModel.Reverse)),
                        live,
                        new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Children = { calibrate, remove } },
                    },
                },
            },
        };
        // The popup would inherit the gear's icon font; text needs the window's font.
        System.Windows.Documents.TextElement.SetFontFamily(popup.Child, FontFamily);
        System.Windows.Documents.TextElement.SetFontSize(popup.Child, 13.0);
        _knobPopup = popup;
        // Escape or the mouse's back button closes it, also while it has the focus.
        popup.PreviewKeyDown += (_, k) => { if (k.Key == System.Windows.Input.Key.Escape) { popup.IsOpen = false; k.Handled = true; } };
        popup.PreviewMouseDown += (_, m) => { if (m.ChangedButton == System.Windows.Input.MouseButton.XButton1) { popup.IsOpen = false; m.Handled = true; } };
        calibrate.Click += (_, _) => { popup.IsOpen = false; OpenCalibration(knob); };
        remove.Click += (_, _) => { popup.IsOpen = false; _viewModel.RemoveKnob(knob.Index); };
        popup.IsOpen = true;
    }

    /// <summary>Back to the knob cards from anywhere, with nothing selected.</summary>
    private void GoHome()
    {
        Dropdown.Close();
        if (_knobPopup is not null) _knobPopup.IsOpen = false;
        UnselectAllTargets();
        _viewModel.SettingsOpen = false;
        PresetsView.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = Visibility.Collapsed;
        CalibrationPage.Visibility = Visibility.Collapsed;
        CardsView.Visibility = Visibility.Visible;
        System.Windows.Input.Keyboard.ClearFocus();
        MarkView();
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => _viewModel.SettingsOpen = !_viewModel.SettingsOpen;

    private void Back_Click(object sender, RoutedEventArgs e) => _viewModel.SettingsOpen = false;

    private void Section_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button b && b.Tag is string name) ShowSection(name);
    }

    /// <summary>Shows one settings section and hides the others.</summary>
    private void ShowSection(string name)
    {
        foreach (NavItem item in SettingsItems) item.IsSelected = item.Tag == name;
        PageGeneral.Visibility = name == "general" ? Visibility.Visible : Visibility.Collapsed;
        PageAppearance.Visibility = name == "appearance" ? Visibility.Visible : Visibility.Collapsed;
        PageOverlay.Visibility = name == "overlay" ? Visibility.Visible : Visibility.Collapsed;
        PageApps.Visibility = name == "apps" ? Visibility.Visible : Visibility.Collapsed;
        PageHardware.Visibility = name == "hardware" ? Visibility.Visible : Visibility.Collapsed;
        SettingsScroll.ScrollToTop();   // each section starts at its top
    }

    /// <summary>The sidebar's Calibrate button: opens the calibration window from anywhere.</summary>
    private void Calibrate_Click(object sender, RoutedEventArgs e) => _viewModel.OpenCalibration();

    private void CalibrateFromSettings_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.SettingsOpen = false;
        _viewModel.OpenCalibration();
    }

    /// <summary>Asks first, then writes the bundled firmware to the board.</summary>
    private async void Flash_Click(object sender, RoutedEventArgs e)
    {
        string? port = _viewModel.FlashPort();
        if (port is null)
        {
            System.Windows.MessageBox.Show(this, "More than one COM port is available. Choose the knob box's port under Connection first.",
                "Flash firmware", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var answer = System.Windows.MessageBox.Show(this,
            $"Write the MAVC-NG firmware to the knob box on {port}?\n\nIt takes about half a minute. Keep the knob box plugged in until it is done.",
            "Flash firmware", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.OK)
            await _viewModel.FlashFirmwareAsync(port);
    }

    private async void Driver_Click(object sender, RoutedEventArgs e) => await _viewModel.InstallDriverAsync();

    private HotkeyHost? _hotkeys;

    /// <summary>The sections of the settings side menu.</summary>
    public System.Collections.ObjectModel.ObservableCollection<NavItem> SettingsItems { get; } = new()
    {
        new NavItem("general", "General"),
        new NavItem("appearance", "Appearance"),
        new NavItem("overlay", "Overlay"),
        new NavItem("apps", "Apps"),
        new NavItem("hardware", "Hardware"),
    };

    /// <summary>Registers every preset's hotkey, in preset order.</summary>
    /// <summary>The presets, for the tray menu.</summary>
    public IReadOnlyList<ViewModels.PresetViewModel> Presets => _viewModel.Presets;

    /// <summary>Turns a preset on or off from the tray menu. Its hotkey follows at once.</summary>
    public void SetPresetEnabled(ViewModels.PresetViewModel preset, bool enabled)
    {
        preset.Enabled = enabled;
        RegisterHotkeys();
    }

    public void RegisterHotkeys()
    {
        if (_hotkeys is null) return;
        _hotkeys.Register(_viewModel.Presets.Select(p => p.Enabled ? p.Hotkey : "").ToList());
    }

    /// <summary>A preset hotkey was pressed.</summary>
    private void RunPreset(int index)
    {
        Services.MixerLog.Throttled($"hotkeypress{index}", $"hotkey for preset {index + 1} pressed", TimeSpan.Zero);
        if (index >= 0 && index < _viewModel.Presets.Count)
            _viewModel.ApplyPreset(_viewModel.Presets[index]);
    }

    /// <summary>Shows or hides the presets page. It replaces the knob cards while open.</summary>
    private void Presets_Click(object sender, RoutedEventArgs e)
    {
        bool open = PresetsView.Visibility != Visibility.Visible;
        CalibrationPage.Visibility = Visibility.Collapsed;
        _viewModel.SettingsOpen = false;   // presets replace the settings, so settings must not count as open
        if (open && _viewModel.SelectedPreset is null) _viewModel.SelectedPreset = _viewModel.Presets.FirstOrDefault();
        PresetsView.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        CardsView.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        SettingsView.Visibility = Visibility.Collapsed;
        MarkView();
    }

    /// <summary>The hotkey box: the next key combination pressed becomes the hotkey. Escape clears it.</summary>
    private void Hotkey_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (sender is not FrameworkElement box || box.DataContext is not PresetViewModel preset) return;
        System.Windows.Input.Key key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        if (key == System.Windows.Input.Key.Escape)
        {
            preset.Hotkey = "";
            e.Handled = true;
            return;
        }
        // Only a real key combination is captured; anything else, such as Tab or a bare modifier, keeps its normal use.
        string? gesture = HotkeyHost.FromKey(key, System.Windows.Input.Keyboard.Modifiers);
        if (gesture is null) return;
        preset.Hotkey = gesture;
        e.Handled = true;
    }

    /// <summary>
    /// The blacklist picker: every known app that is not on the blacklist yet, searchable. A typed name that is not
    /// in the list can be added too, for apps that have not played sound yet.
    /// </summary>
    private void AddBlacklist_Click(object sender, RoutedEventArgs e)
    {
        if (Dropdown.ConsumeClosingPress() || sender is not FrameworkElement button) return;
        Dropdown.Show(button, () =>
        {
            var hidden = new HashSet<string>(_viewModel.HiddenNames, StringComparer.OrdinalIgnoreCase);
            var apps = _viewModel.Targets.Where(t => t.Kind == MavcNg.Core.Knobs.TargetKind.Application && !hidden.Contains(t.Name))
                .Select(t => t.Name).ToList();
            var rows = new List<DropdownRow> { DropdownRow.Header("Apps") };
            rows.AddRange(apps.Select(name => new DropdownRow(name, false, null, () => _viewModel.AddHidden(name))));
            string typed = Dropdown.SearchText;
            if (typed.Length > 0 && !apps.Contains(typed, StringComparer.OrdinalIgnoreCase) && !hidden.Contains(typed))
            {
                rows.Add(DropdownRow.Separator);
                rows.Add(new DropdownRow($"Add “{typed}”", false, null, () => _viewModel.AddHidden(typed)));
            }
            return rows;
        }, searchable: true);
    }

    /// <summary>Opens a link from the settings in the default browser.</summary>
    private void Link_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void AddApp_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AddKnownApp(NewAppBox.Text);
        NewAppBox.Clear();
    }

    /// <summary>Opens the calibration tool for one knob, or brings it forward if it is already open.</summary>
    /// <summary>Shows the calibration page for a knob. It replaces the knob cards, like presets and settings.</summary>
    private void OpenCalibration(KnobViewModel knob)
    {
        Dropdown.Close();
        _viewModel.SettingsOpen = false;
        CardsView.Visibility = Visibility.Collapsed;
        PresetsView.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = Visibility.Collapsed;
        CalibrationPage.Visibility = Visibility.Visible;
        _calibration.ShowFor(knob);
        MarkView();
    }

    /// <summary>Closing the window hides it to the tray. The tray menu's Exit really closes the app.</summary>
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_viewModel.Dirty)
        {
            var answer = System.Windows.MessageBox.Show(this, "You have unsaved changes. Save them before closing?",
                "MAVC-NG", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel)
            {
                e.Cancel = true;
                return;
            }
            if (answer == MessageBoxResult.Yes) _viewModel.SaveCommand.Execute(null);
            else _viewModel.RevertCommand.Execute(null);
        }

        if (App.IsExiting) return;
        e.Cancel = true;
        Hide();
    }

    /// <summary>The targets being dragged from one knob, and the knob they come from.</summary>
    private sealed record DragPayload(KnobViewModel Source, KnobTarget[] Targets);

    private const string DragFormat = "MavcNg.Targets";
    private System.Windows.Point _dragStart;

    // A press on a target that is already selected keeps the whole selection, so a drag can move all of it.
    // If the mouse is released without a drag, the selection shrinks to that one target (a plain click).
    private KnobTarget? _plainClickTarget;
    private System.Windows.Controls.Primitives.Popup? _dragPopup;

    private bool _deselectOnRelease;

    /// <summary>
    /// A plain press on a target that is already selected: it is kept for a drag, and on release without a drag
    /// it is selected alone, or deselected when it was the only one selected.
    /// </summary>
    private void Targets_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _plainClickTarget = null;
        if (sender is not System.Windows.Controls.ListBox list) return;
        if (System.Windows.Input.Keyboard.Modifiers != System.Windows.Input.ModifierKeys.None) return;

        var item = FindAncestor<System.Windows.Controls.ListBoxItem>(e.OriginalSource as DependencyObject);
        if (item is null || !item.IsSelected || item.DataContext is not KnobTarget target) return;

        _plainClickTarget = target;
        _deselectOnRelease = list.SelectedItems.Count == 1;
        e.Handled = true;
    }

    private void Targets_PreviewMouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_plainClickTarget is null || sender is not System.Windows.Controls.ListBox list) return;
        if (_deselectOnRelease)
        {
            list.SelectedItems.Remove(_plainClickTarget);
        }
        else
        {
            list.SelectedItems.Clear();
            list.SelectedItem = _plainClickTarget;
        }
        _plainClickTarget = null;
    }

    /// <summary>Starts dragging the selected targets once the mouse has moved far enough.</summary>
    private void Targets_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
        if (sender is not System.Windows.Controls.ListBox list || list.DataContext is not KnobViewModel knob) return;

        System.Windows.Point p = e.GetPosition(null);
        if (Math.Abs(p.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(p.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        KnobTarget[] picked = list.SelectedItems.OfType<KnobTarget>().ToArray();
        if (picked.Length == 0) return;
        _plainClickTarget = null;

        // The floating label under the mouse: the names of everything being dragged.
        _dragPopup = new System.Windows.Controls.Primitives.Popup
        {
            AllowsTransparency = true,
            IsHitTestVisible = false,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Absolute,
            Child = new Border
            {
                Background = (System.Windows.Media.Brush)FindResource("BrushSurface"),
                BorderBrush = (System.Windows.Media.Brush)FindResource("BrushAccent"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6, 10, 6),
                Child = new TextBlock { Text = string.Join(", ", picked.Select(t => t.ToString())) },
            },
        };
        _dragPopup.IsOpen = true;
        MoveDragPopup();

        DragDrop.DoDragDrop(list, new System.Windows.DataObject(DragFormat, new DragPayload(knob, picked)), System.Windows.DragDropEffects.Move);

        _dragPopup.IsOpen = false;
        _dragPopup = null;
    }

    private void Targets_GiveFeedback(object sender, System.Windows.GiveFeedbackEventArgs e) => MoveDragPopup();

    /// <summary>Escape clears the target selection.</summary>
    private void Targets_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Escape || sender is not System.Windows.Controls.ListBox list) return;
        list.UnselectAll();
        e.Handled = true;
        return;
    }

    /// <summary>Puts the floating label just below and right of the mouse, in device-independent units.</summary>
    private void MoveDragPopup()
    {
        if (_dragPopup is null || !GetCursorPos(out POINT cursor)) return;
        double scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        _dragPopup.HorizontalOffset = cursor.X / scale + 14;
        _dragPopup.VerticalOffset = cursor.Y / scale + 14;
    }

    private static T? FindAncestor<T>(DependencyObject? start) where T : DependencyObject
    {
        for (DependencyObject? d = start; d is not null; d = System.Windows.Media.VisualTreeHelper.GetParent(d))
            if (d is T match) return match;
        return null;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    /// <summary>Drop on a target list: reorders within the knob, or inserts at the row dropped on.</summary>
    private void Targets_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (sender is not System.Windows.Controls.ListBox list || list.DataContext is not KnobViewModel target) return;
        if (e.Data.GetData(DragFormat) is not DragPayload payload) return;
        e.Handled = true;

        int index = RowIndexAt(list, e.OriginalSource as DependencyObject);
        if (ReferenceEquals(payload.Source, target))
        {
            target.MoveTargets(payload.Targets, index);
            return;
        }
        foreach (KnobTarget t in payload.Targets)
        {
            target.InsertTarget(t, index++);
            payload.Source.RemoveTarget(t);
        }
    }

    private void Targets_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DragFormat) ? System.Windows.DragDropEffects.Move : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>The position of the row under the mouse; the end of the list when it is below the last row.</summary>
    private static int RowIndexAt(System.Windows.Controls.ListBox list, DependencyObject? origin)
    {
        for (DependencyObject? d = origin; d is not null && d != list; d = System.Windows.Media.VisualTreeHelper.GetParent(d))
        {
            if (d is System.Windows.Controls.ListBoxItem item)
                return list.ItemContainerGenerator.IndexFromContainer(item);
        }
        return list.Items.Count;
    }

    /// <summary>Enter applies a typed percentage on a card and leaves the box.</summary>
    private void Level_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter || sender is not System.Windows.Controls.TextBox box) return;
        box.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
        System.Windows.Input.Keyboard.ClearFocus();
        e.Handled = true;
    }

    private const string KnobDragFormat = "MavcNg.Knob";

    /// <summary>Dragging a knob's number starts moving the whole knob.</summary>
    private void KnobHandle_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
        if (sender is not FrameworkElement { DataContext: KnobViewModel knob } handle) return;
        System.Windows.DragDrop.DoDragDrop(handle, new System.Windows.DataObject(KnobDragFormat, knob.Index), System.Windows.DragDropEffects.Move);
    }

    // A knob being moved: caught on the way down (preview), so the target lists and text boxes inside the card
    // cannot refuse it first.
    private void Card_PreviewDragOver(object sender, System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(KnobDragFormat)) return;
        e.Effects = System.Windows.DragDropEffects.Move;
        e.Handled = true;
    }

    private void Card_PreviewDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetData(KnobDragFormat) is not int from || sender is not FrameworkElement { DataContext: KnobViewModel target }) return;
        e.Handled = true;
        int to = target.Index;
        Dispatcher.BeginInvoke(() => _viewModel.MoveKnob(from, to));   // after the drag has finished
    }

    private void Card_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DragFormat) || e.Data.GetDataPresent(KnobDragFormat) ? System.Windows.DragDropEffects.Move : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>Moves the dragged targets onto the knob the card belongs to.</summary>
    private void Card_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (sender is not FrameworkElement card || card.DataContext is not KnobViewModel target) return;
        if (e.Data.GetData(KnobDragFormat) is int from)
        {
            int to = target.Index;
        Dispatcher.BeginInvoke(() => _viewModel.MoveKnob(from, to));   // after the drag has finished
            e.Handled = true;
            return;
        }
        if (e.Data.GetData(DragFormat) is not DragPayload payload) return;
        e.Handled = true;
        if (ReferenceEquals(payload.Source, target)) return;

        foreach (KnobTarget t in payload.Targets)
        {
            if (!target.Chosen.Contains(t)) target.ToggleTarget(t);
            payload.Source.RemoveTarget(t);
        }
    }

    /// <summary>Brings the window back from the tray.</summary>
    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
}
