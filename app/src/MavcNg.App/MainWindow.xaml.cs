using AppKit.Controls;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using MavcNg.App.Helpers;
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
        SetResourceReference(IconSizeProperty, "ControlHeight");
        AppKit.Controls.Scaling.Register(this, () => _viewModel.UiScale, percent => _viewModel.UiScale = percent);
        _viewModel = new MainViewModel(Dispatcher, configPath);
        if (App.IsDev) Title = "MAVC-NG (dev)";
        DataContext = _viewModel;
        _calibration = new CalibrationView(_viewModel);
        CalibrationPage.Children.Add(_calibration);
        _viewModel.CalibrationRequested += (_, _) => OpenCalibration();
        _viewModel.AppsRefreshed += (_, _) => Dropdown.Rebuild();

        _overlay = new OverlayWindow();
        _overlay.Clicked += () => ShowFromTray();
        _overlay.IsVisibleChanged += (_, _) => _viewModel.OverlayInView = _overlay.IsVisible;
        _viewModel.OverlaySoundRead += _overlay.ShowSound;
        _viewModel.LevelShown += (_, e) =>
        {
            if (!_viewModel.ShowOverlay) return;
            ShowOverlay(e.Knob, e.Level, _viewModel.OverlayHideSeconds);
        };

        _viewModel.PropertyChanged += OnViewModelChanged;
        _viewModel.PinReadingsChanged += Dropdown.UpdateLive;
        _viewModel.MicLevelsChanged += Dropdown.UpdateLive;
        WrapSwitchLabels(SettingsView);
        PresetsGrid.SizeChanged += (_, _) => ArrangePage(PresetsGrid, PresetsNav, PresetsLine, PresetsBody, PresetsMenu);
        SettingsView.SizeChanged += (_, _) => ArrangePage(SettingsView, SettingsNav, SettingsLine, SettingsBody, SettingsMenu);
        // The narrowest window follows the busiest knob, so its targets are never cut off.
        void WatchTargets(KnobViewModel knob) => ((System.Collections.Specialized.INotifyCollectionChanged)knob.Chosen).CollectionChanged += (_, _) => ApplyMinWidth();
        foreach (KnobViewModel knob in _viewModel.Knobs) WatchTargets(knob);
        _viewModel.Knobs.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null) foreach (KnobViewModel knob in e.NewItems) WatchTargets(knob);
            ApplyMinWidth();
        };
        ApplySidebar();
        ApplyScale();
        // Back where it was and as big as it was; only the very first start is sized to the cards.
        Loaded += (_, _) =>
        {
            if (!RestoreWindow()) FitToContent();
            _noticeTimer.Tick += (_, _) => { _noticeTimer.Stop(); if (!_viewModel.Connected) ConnectionNotice.Visibility = Visibility.Visible; };
            WatchConnection();
            MarkView();   // Home is the open page at start (the fit used to mark it; a restored window skips the fit)
            ApplyMinHeight();
            _windowReady = true;
            StartUpdateCheck();
        };
        _saveWindowTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _saveWindowTimer.Tick += (_, _) => { _saveWindowTimer.Stop(); SaveWindowNow(); };
        SizeChanged += (_, _) =>
        {
            if (_viewModel.RowsLayout) UpdateTargetsWidth();
            QueueWindowSave();
        };
        LocationChanged += (_, _) => QueueWindowSave();
        StateChanged += (_, _) => QueueWindowSave();
        CardsView.IsVisibleChanged += (_, _) => TellCardsInView();
        StateChanged += (_, _) => TellCardsInView();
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
            // Everything shown: the full row, with room for the busiest knob's targets side by side.
            Compact = false;
            Stacked = false;
            TargetsRoom = NeededTargetsRoom();
            UpdateLayout();
            cardsWidth = RowsCardWidth + TargetsRoom;
        }
        else
        {
            cardsWidth = knobs * 160 + 16 + IconSize;
        }

        // The height they need at that width, and the sidebar's own height.
        CardsView.Measure(new System.Windows.Size(cardsWidth, double.PositiveInfinity));
        Sidebar.Measure(new System.Windows.Size(SidebarColumn.ActualWidth, double.PositiveInfinity));
        double height = Math.Max(CardsView.DesiredSize.Height + HomePage.Padding.Top + HomePage.Padding.Bottom + MainArea.Margin.Top + MainArea.Margin.Bottom, Sidebar.DesiredSize.Height + 12);
        double width = SidebarColumn.ActualWidth + ContentGap + cardsWidth;

        var area = CurrentWorkArea();
        SizeToContent = SizeToContent.Manual;
        if (smallest)
        {
            Width = Math.Min(area.Width, width + chromeW);
            Height = Math.Min(area.Height, height + chromeH);
            // Keep it on screen where it is.
            SettleToContent(area, chromeH);
            Left = Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - Width));
            Top = Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - Height));
            return;
        }

        Width = Math.Min(area.Width, Math.Max(960, width + chromeW));
        Height = Math.Min(area.Height, Math.Max(560, height + chromeH));
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top + 60;
    }

    /// <summary>The usable area (without the taskbar) of the screen the window is on, in the window's own units.</summary>
    private Rect CurrentWorkArea()
    {
        var screen = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        var scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? System.Windows.Media.Matrix.Identity;
        var work = screen.WorkingArea;
        return new Rect(work.Left * scale.M11, work.Top * scale.M22, work.Width * scale.M11, work.Height * scale.M22);
    }

    /// <summary>The size the last Fit press gave the window, so a second press at that size can go smaller.</summary>
    private System.Windows.Size? _fittedSize;

    /// <summary>
    /// Fit window: the first press sizes the window so everything is shown without scrolling.
    /// Pressed again at that size, it goes as small as the window may be (the list then scrolls).
    /// </summary>
    /// <summary>
    /// Makes the window exactly as tall as its cards need at its current width, with no scroll bar and no empty space
    /// below them: the window may end up in another state than the estimate was made for (other card heights),
    /// so this measures what the cards really need. Grows by whatever still scrolls and gives back any empty space,
    /// until neither is left. Never shorter than the sidebar needs, never off the screen.
    /// </summary>
    private void SettleToContent(Rect area, double chromeH)
    {
        for (int i = 0; i < 5; i++)
        {
            UpdateLayout();
            var scroller = VisualChildren<System.Windows.Controls.ScrollViewer>(CardsView).FirstOrDefault();
            if (scroller is null) break;
            var panel = VisualChildren<Helpers.FillPanel>(CardsView).FirstOrDefault();
            // Rows: the cards' own height against the room they have (positive: empty space, negative: scrolling).
            double spare = panel is null ? -Math.Ceiling(scroller.ScrollableHeight) : Math.Floor(scroller.ViewportHeight - panel.DesiredSize.Height);
            double moreW = Math.Ceiling(scroller.ScrollableWidth);
            if (Math.Abs(spare) < 1 && moreW <= 0) break;
            double sidebarNeeds = Sidebar.DesiredSize.Height + 12 + chromeH;
            Height = Math.Clamp(Height - spare, Math.Min(area.Height, Math.Max(MinHeight, sidebarNeeds)), area.Height);
            Width = Math.Min(area.Width, Width + moreW);
        }
    }

    /// <summary>For the tray menu: every connected microphone, whether it is playing, and a toggle.</summary>
    public IReadOnlyList<MavcNg.Audio.MicInfo> MicrophoneList() => _viewModel.Microphones();

    public bool MicrophoneIsListening(string id) => _viewModel.MicIsListening(id);

    public void ToggleMicrophone(string id) => _viewModel.ToggleMicListening(id);

    /// <summary>The microphone list: every connected microphone with its live loudness. A click plays that one through the speakers.</summary>
    private void Microphones_Click(object sender, RoutedEventArgs e)
    {
        if (Dropdown.ConsumeClosingPress()) return;   // the press that closed the list must not open it again
        _viewModel.MicTestOpened();
        Dropdown.Show((FrameworkElement)sender, BuildMicrophoneRows, onClosed: _viewModel.MicTestClosed);
    }

    private IEnumerable<DropdownRow> BuildMicrophoneRows()
    {
        var mics = _viewModel.Microphones();
        if (mics.Count == 0)
        {
            yield return new DropdownRow("No microphone is connected", false, null, () => { }, KeepOpen: true);
            yield break;
        }
        foreach (var mic in mics)
        {
            string id = mic.Id;
            yield return new DropdownRow(mic.Name, _viewModel.MicIsListening(id), null,
                () => { _viewModel.ToggleMicListening(id); Dropdown.Rebuild(); }, KeepOpen: true)
            {
                Detail = () => $"{_viewModel.MicLevel(id)}%",
                Hot = () => _viewModel.MicLevel(id) >= MavcNg.Audio.LevelMeter.HeardPercent,
            };
        }
    }

    private void Fit_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;

        if (_fittedSize is { } fitted && Math.Abs(Width - fitted.Width) < 3 && Math.Abs(Height - fitted.Height) < 3)
        {
            var area = CurrentWorkArea();
            // As narrow as the window may be, and as short as the sidebar's buttons allow.
            double chromeH = ActualHeight - (Content as FrameworkElement)?.ActualHeight ?? 0;
            Sidebar.Measure(new System.Windows.Size(SidebarColumn.ActualWidth, double.PositiveInfinity));
            Width = MinWidth;
            Height = Math.Min(area.Height, Math.Max(MinHeight, Sidebar.DesiredSize.Height + 12 + chromeH));
            // Then exactly what the cards need at that width: every knob visible, nothing to scroll.
            SettleToContent(area, chromeH);
            Left = Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - Width));
            Top = Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - Height));
            _fittedSize = null;
            return;
        }

        FitToContent(smallest: true);
        _fittedSize = new System.Windows.Size(Width, Height);
    }

    public static readonly DependencyProperty IconSizeProperty =
        DependencyProperty.Register(nameof(IconSize), typeof(double), typeof(MainWindow), new PropertyMetadata(0.0));

    /// <summary>The side of a square icon button. It follows the style, like the height of every control.</summary>
    public double IconSize => (double)GetValue(IconSizeProperty);

    /// <summary>What the window needs across besides the sidebar's and the cards' own widths: the space round the areas and on the page.</summary>
    private double ContentGap => new[] { MainArea.Margin, HomePage.Padding, CardsView.Margin }.Sum(space => space.Left + space.Right);

    /// <summary>Icons only (an icon and 8 px on each side), or icons with their names.</summary>
    private double SidebarWidth => IconSize + 16 + (_viewModel.SidebarExpanded ? 108 : 0) + Sidebar.Margin.Left + Sidebar.Margin.Right;

    private void ApplySidebar()
    {
        SidebarColumn.Width = new GridLength(SidebarWidth);
        ApplyMinWidth();
        ApplyMinHeight();
    }

    /// <summary>
    /// The shortest the window may get: tall enough for every sidebar button (more of them while Save and Discard show),
    /// so none is cut off. The cards scroll instead.
    /// </summary>
    private void ApplyMinHeight()
    {
        if (ActualHeight <= 0 || Content is not FrameworkElement content) return;
        Sidebar.Measure(new System.Windows.Size(SidebarColumn.ActualWidth, double.PositiveInfinity));
        double chromeH = ActualHeight - content.ActualHeight;
        // Rows: also room for the presets, the tools and a card or two when the window is narrow.
        MinHeight = Math.Max(_viewModel.RowsLayout ? 420 : 300, (Sidebar.DesiredSize.Height + 12) * (_viewModel.UiScale / 100.0) + chromeH);
    }

    private const double WindowFrame = 20;
    /// <summary>Below this width the presets and settings pages put their section list above the content.</summary>
    private const double PageNarrowBelow = 584;

    public static readonly DependencyProperty KnobTableNarrowProperty =
        DependencyProperty.Register(nameof(KnobTableNarrow), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    /// <summary>The Hardware page is too narrow for the four columns of its knob table, so each knob takes two lines.</summary>
    public bool KnobTableNarrow
    {
        get => (bool)GetValue(KnobTableNarrowProperty);
        private set => SetValue(KnobTableNarrowProperty, value);
    }

    // The columns need 70 for the name at the very least, then 112, 92 and 160 (the widest pin name).
    private void PageHardware_SizeChanged(object sender, SizeChangedEventArgs e) => KnobTableNarrow = PageHardware.ActualWidth < 520;

    public static readonly DependencyProperty TargetsRoomProperty =
        DependencyProperty.Register(nameof(TargetsRoom), typeof(double), typeof(MainWindow), new PropertyMetadata(0.0));

    /// <summary>
    /// How wide a knob's targets and their "+" may get in its row at this window width. They take only what they need
    /// of it, and the slider gets the rest; what does not fit wraps below and the card grows taller.
    /// </summary>
    public double TargetsRoom
    {
        get => (double)GetValue(TargetsRoomProperty);
        private set => SetValue(TargetsRoomProperty, value);
    }

    /// <summary>One target of the largest size (170 and its gap 6) and the "+".</summary>
    private double MinTargetsRoom => 176 + IconSize;

    /// <summary>Wide enough for a handful of targets; more than that wraps even in a very wide window.</summary>
    private double MaxTargetsRoom => 3 * 176 + IconSize;

    /// <summary>What the knob with the most targets needs to show them all on one line, with their "+".</summary>
    private double NeededTargetsRoom()
    {
        double Width(KnobTarget target)
        {
            var text = new System.Windows.Controls.TextBlock { Text = target.ToString(), FontFamily = FontFamily, FontSize = FontSize };
            text.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
            return Math.Min(170, Math.Ceiling(text.DesiredSize.Width) + 14 + 26 + 2) + 6;   // the bubble's margins, its border and the gap
        }
        double widest = _viewModel.Knobs.Select(k => k.Chosen.Sum(Width)).DefaultIfEmpty(0).Max();
        return Math.Clamp(widest + IconSize, MinTargetsRoom, MaxTargetsRoom);
    }

    public static readonly DependencyProperty CompactProperty =
        DependencyProperty.Register(nameof(Compact), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    /// <summary>
    /// The rows layout in a window too narrow for a full row: each knob shrinks to its number, the slider and a
    /// three-dot menu that holds everything else.
    /// </summary>
    public bool Compact
    {
        get => (bool)GetValue(CompactProperty);
        private set => SetValue(CompactProperty, value);
    }

    public static readonly DependencyProperty StackedProperty =
        DependencyProperty.Register(nameof(Stacked), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    /// <summary>
    /// The rows layout in a window a little too narrow for one line: name, percentage, slider, Add target and gear stay
    /// on the first line and the targets wrap on a second line below, so nothing is hidden and the card just grows taller.
    /// </summary>
    public bool Stacked
    {
        get => (bool)GetValue(StackedProperty);
        private set => SetValue(StackedProperty, value);
    }

    /// <summary>What a compact row needs: card margin, edge and padding 30, name 68, slider 80, and the three-dot button with its gap 12.</summary>
    private double CompactCardWidth => 30 + 68 + 80 + 20 + IconSize;

    /// <summary>
    /// What a stacked row needs at the very least: card margin, edge and padding 38, name 84 and its gap 12, a slider at its
    /// 60 px minimum with its gap 12, the percentage 48 and the gear with its gap 6. With more room the slider grows.
    /// </summary>
    private double StackedCardWidth => 38 + 96 + 72 + 48 + 6 + IconSize;

    private void UpdateTargetsWidth()
    {
        double scale = _viewModel.UiScale / 100.0;
        // The width of the content itself, without the window frame, in the content's own units. The frame is not a fixed
        // size, and a guess that is a few pixels off puts a freshly fitted window into the next narrower state.
        double content = Content is FrameworkElement { ActualWidth: > 0 } root ? root.ActualWidth : (ActualWidth - WindowFrame) / scale;
        double inner = content - SidebarWidth - ContentGap;
        // Three steps as the window narrows: one line, then the targets on a second line, then only number, slider and menu.
        bool rows = _viewModel.RowsLayout && inner > 0;
        Compact = rows && inner < StackedCardWidth;
        Stacked = rows && inner >= StackedCardWidth && inner < RowsCardWidth + MinTargetsRoom;
        TargetsRoom = Math.Clamp(inner - RowsCardWidth, MinTargetsRoom, MaxTargetsRoom);
    }

    /// <summary>
    /// The narrowest the window may get. In the rows layout that is a compact row (number, slider, menu);
    /// the columns layout can be somewhat wider.
    /// </summary>
    private void ApplyMinWidth()
    {
        double scale = _viewModel.UiScale / 100.0;
        double inset = Content is FrameworkElement root ? root.Margin.Left + root.Margin.Right : 0;
        // The pages (presets, settings, calibration) fit themselves into whatever room there is (see ArrangePage),
        // so opening one never makes the window bigger.
        MinWidth = _viewModel.RowsLayout ? (SidebarWidth + ContentGap + CompactCardWidth) * scale + WindowFrame + inset : 420;
        UpdateTargetsWidth();
    }

    /// <summary>
    /// The width one row card needs besides its targets: card margin, edge and padding 38, name 112, slider at least 140,
    /// the percentage 48, the gap before the targets 20 and the gear with its gap 12.
    /// </summary>
    private double RowsCardWidth => 38 + 112 + 140 + 48 + 20 + 12 + IconSize;

    /// <summary>Shows the overlay for about a second after an overlay setting changes, so you can see the result.</summary>
    private void FlashOverlay()
    {
        int first = _viewModel.Knobs.ToList().FindIndex(k => k.ShowInOverlay);
        if (first < 0) return;
        ShowOverlay(first, _viewModel.Knobs[first].Level, 1.0);
    }

    /// <summary>The name drawn on the overlay: with the knob number ("#2 Discord"), or without it ("Discord", or "Knob").</summary>
    private string OverlayTitle(KnobViewModel knob) =>
        _viewModel.OverlayIndex ? knob.LongTitle : knob.Name.Length > 0 ? knob.Name : "Knob";

    /// <summary>
    /// A pin list shows the live position of every pin while it is open, so turning a knob lights up its pin.
    /// The knob box sends the readings only while a list is open.
    /// </summary>
    private void PinButton_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not ChoiceButton button || button.Detail is not null) return;
        button.Detail = option => option is Choice { Name: var name } && int.TryParse(name, out int pin) ? _viewModel.PinReadingText(pin) : "";
        button.DetailHot = option => option is Choice { Name: var name } && int.TryParse(name, out int pin) && _viewModel.PinReadingMoving(pin);
        button.MenuOpened += _viewModel.BeginPinScan;
        button.MenuClosed += _viewModel.EndPinScan;
    }

    private void ResetPins_Click(object sender, RoutedEventArgs e) => _viewModel.ResetPins();

    private void ResetOverlayLook_Click(object sender, RoutedEventArgs e) => _viewModel.ResetOverlayLook();

    /// <summary>Shows the knob that moved, or every knob with that one highlighted, as set on the Overlay page.</summary>
    private void ShowOverlay(int knob, int level, double hideSeconds)
    {
        var look = new OverlayLook(_viewModel.OverlayStyle, _viewModel.OverlayNeedle, _viewModel.OverlayNumber, _viewModel.OverlayIndicator,
            _viewModel.OverlayName, _viewModel.OverlayBackground, _viewModel.OverlayScale / 100.0, _viewModel.OverlayOpacity,
            _viewModel.OverlayIndex, _viewModel.OverlayTextColor, _viewModel.OverlayBackgroundColor, _viewModel.OverlayBarColor,
            _viewModel.OverlayHalo, _viewModel.OverlayHaloSize, _viewModel.OverlayHaloColor);
        var knobs = _viewModel.Knobs;
        // A knob switched off for the overlay is left out, and turning it shows nothing.
        if (knob < knobs.Count && !knobs[knob].ShowInOverlay) return;
        var shown = knobs.Select((k, i) => (Knob: k, Index: i)).Where(x => x.Knob.ShowInOverlay).ToList();
        if (_viewModel.OverlayShowAll && shown.Count > 1)
        {
            var all = shown.Select(x => new OverlayKnob(x.Index + 1, OverlayTitle(x.Knob), x.Index == knob ? level : x.Knob.Level)).ToList();
            _overlay.ShowKnobs(all, shown.FindIndex(x => x.Index == knob), look, _viewModel.OverlayX, _viewModel.OverlayY, hideSeconds, _viewModel.OverlayClickable);
        }
        else
            _overlay.ShowLevel(new OverlayKnob(knob + 1, knob < knobs.Count ? OverlayTitle(knobs[knob]) : null, level), look,
                _viewModel.OverlayX, _viewModel.OverlayY, hideSeconds, _viewModel.OverlayClickable);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SettingsOpen))
            ShowSettings(_viewModel.SettingsOpen);
        if (e.PropertyName is { } name && name.StartsWith("Overlay", StringComparison.Ordinal) && name != nameof(MainViewModel.OverlayClickable))
            FlashOverlay();
        if (e.PropertyName == nameof(MainViewModel.Connected))
        {
            PlayPlug(_viewModel.Connected);
            WatchConnection();
        }
        if (e.PropertyName is nameof(MainViewModel.SidebarExpanded) or nameof(MainViewModel.SelectedStyle))
            ApplySidebar();
        if (e.PropertyName == nameof(MainViewModel.UiScale))
            ApplyScale();
        if (e.PropertyName is nameof(MainViewModel.UiScale) or nameof(MainViewModel.RowsLayout))
        {
            ApplyMinWidth();
            ApplyMinHeight();
        }
        // Save and Discard appear and disappear in the sidebar.
        if (e.PropertyName is nameof(MainViewModel.Dirty) or nameof(MainViewModel.UiScale) or nameof(MainViewModel.SelectedStyle))
            Dispatcher.BeginInvoke(ApplyMinHeight, System.Windows.Threading.DispatcherPriority.Loaded);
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
        const double Out = -22;   // the plug's place above the socket, outside the clipped icon
        const double Alone = -5;  // the socket's place without a plug: the middle of the icon
        if (DateTime.UtcNow - _startedAt < TimeSpan.FromSeconds(3))
        {
            SocketMove.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, null);
            PlugMove.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, null);
            PlugGroup.BeginAnimation(UIElement.OpacityProperty, null);
            PlugLight.BeginAnimation(UIElement.OpacityProperty, null);
            SocketMove.Y = connected ? 0 : Alone;
            PlugMove.Y = connected ? 0 : Out;
            PlugGroup.Opacity = connected ? 1 : 0;
            PlugLight.Opacity = connected ? 1 : 0;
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
            // Plugging in: the socket makes room, the plug appears at the top, speeds up into the socket, and stops flush. Then the socket lights up.
            SocketMove.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, Anim(Alone, 0, 200, 0, System.Windows.Media.Animation.EasingMode.EaseOut));
            PlugGroup.BeginAnimation(UIElement.OpacityProperty, Anim(0, 1, 120));
            PlugMove.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, Anim(Out, 0, 420, 0, System.Windows.Media.Animation.EasingMode.EaseIn));
            PlugLight.BeginAnimation(UIElement.OpacityProperty, Anim(0, 1, 200, 420));
        }
        else
        {
            // Unplugging: the light goes out, then the plug pulls out upward and fades, and the socket goes back to the middle.
            PlugLight.BeginAnimation(UIElement.OpacityProperty, Anim(1, 0, 100));
            PlugMove.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, Anim(0, Out, 380, 80, System.Windows.Media.Animation.EasingMode.EaseOut));
            PlugGroup.BeginAnimation(UIElement.OpacityProperty, Anim(1, 0, 160, 300));
            SocketMove.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, Anim(0, Alone, 200, 380, System.Windows.Media.Animation.EasingMode.EaseOut));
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
        ApplyMinWidth();
        ApplyMinHeight();
    }

    /// <summary>
    /// The kit's Switch shows its label on one line, so on a narrow page a long label would be cut off. Its text is put
    /// in a wrapping text block instead: the same look, it just wraps.
    /// </summary>
    private void WrapSwitchLabels(DependencyObject root)
    {
        var style = (Style)FindResource("Switch");
        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is System.Windows.Controls.Primitives.ToggleButton toggle && ReferenceEquals(toggle.Style, style) && toggle.Content is string text)
            {
                var label = new System.Windows.Controls.TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
                // The switch gives its label all the width it asks for, so the label is held to the room on the page
                // (less the switch itself) to make it wrap.
                label.SetBinding(MaxWidthProperty, new System.Windows.Data.Binding(nameof(ActualWidth))
                {
                    RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(System.Windows.Controls.StackPanel), 1),
                    Converter = new Helpers.CapWidth(),
                    ConverterParameter = "4000,60",
                });
                toggle.Content = label;
            }
            if (child is DependencyObject node) WrapSwitchLabels(node);
        }
    }

    /// <summary>
    /// The presets and settings pages in a narrow window: the section list moves above the content and puts its
    /// entries side by side, and the content gets less padding. Wide again, both go back. A page never makes the
    /// window bigger; it fits into the room there is.
    /// </summary>
    private static void ArrangePage(Grid page, Border nav, Border line, Border body, NavMenu menu)
    {
        bool narrow = page.ActualWidth > 0 && page.ActualWidth < PageNarrowBelow;
        menu.Horizontal = narrow;
        PageParts.Arrange(narrow, nav, line, body);
    }

    private void Home_Click(object sender, RoutedEventArgs e) => GoHome();

    /// <summary>
    /// The small settings of one knob, under its gear: whether the knob box moves it, its direction, where the
    /// potentiometer is now, and a way to calibrate it.
    /// </summary>
    private System.Windows.Controls.Primitives.Popup? _knobPopup;
    private readonly CalibrationView _calibration;

    private readonly System.Windows.Threading.DispatcherTimer _saveWindowTimer;
    private bool _windowReady;

    /// <summary>Puts the window back where it was and as big as it was. False when nothing was saved or it would be off screen.</summary>
    private bool RestoreWindow()
    {
        if (_viewModel.SavedWindow is not { } saved) return false;
        double width = Math.Max(MinWidth, saved.Width), height = Math.Max(MinHeight, saved.Height);
        var screens = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        // The title bar has to be reachable on some screen, otherwise the window could not be moved back.
        var visible = Rect.Intersect(new Rect(saved.Left, saved.Top, width, 40), screens);
        if (visible.IsEmpty || visible.Width < 120) return false;

        SizeToContent = SizeToContent.Manual;
        Left = saved.Left;
        Top = saved.Top;
        Width = width;
        Height = height;
        if (saved.Maximized) WindowState = WindowState.Maximized;
        return true;
    }

    private void QueueWindowSave()
    {
        if (!_windowReady) return;
        _saveWindowTimer.Stop();
        _saveWindowTimer.Start();
    }

    /// <summary>Remembers the window's place and size (when maximised, the size it returns to).</summary>
    private void SaveWindowNow()
    {
        if (!_windowReady || WindowState == WindowState.Minimized) return;
        bool maximized = WindowState == WindowState.Maximized;
        Rect bounds = maximized ? RestoreBounds : new Rect(Left, Top, Width, Height);
        if (bounds.IsEmpty) return;
        _viewModel.SaveWindow(Math.Round(bounds.Left), Math.Round(bounds.Top), Math.Round(bounds.Width), Math.Round(bounds.Height), maximized);
    }

    /// <summary>The live sound levels are only read while the knob cards are on the screen.</summary>
    private void TellCardsInView() => _viewModel.CardsInView = CardsView.IsVisible && WindowState != WindowState.Minimized;

    private void KnobSettings_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: KnobViewModel knob } button) ShowKnobSettings(knob, button, System.Windows.Controls.Primitives.PlacementMode.Bottom);
    }

    /// <summary>The right button does not select a target or put a cursor in a box: it is for the knob's settings.</summary>
    private void Card_PreviewMouseRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e) => e.Handled = !IsInTypedBox(e);

    private void Card_PreviewMouseRightButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (IsInTypedBox(e) || sender is not FrameworkElement { DataContext: KnobViewModel knob } card) return;
        ShowKnobSettings(knob, card, System.Windows.Controls.Primitives.PlacementMode.MousePoint);
        e.Handled = true;
    }

    /// <summary>Whether the mouse is in the text box being typed in. That one keeps its own menu, with Cut, Copy and Paste.</summary>
    private static bool IsInTypedBox(RoutedEventArgs e) =>
        System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox box && e.OriginalSource is DependencyObject origin && IsInside(origin, box);

    /// <summary>Opens the settings of one knob, at the button or the card that was clicked.</summary>
    private void ShowKnobSettings(KnobViewModel knob, FrameworkElement anchor, System.Windows.Controls.Primitives.PlacementMode placement)
    {
        System.Windows.Controls.Primitives.ToggleButton Switch(string text, string path, string? tip = null)
        {
            var toggle = new System.Windows.Controls.Primitives.ToggleButton { Content = text, ToolTip = tip, Style = (Style)FindResource("Switch"), Margin = new Thickness(0, 0, 0, 10) };
            toggle.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,
                new System.Windows.Data.Binding(path) { Source = knob, Mode = System.Windows.Data.BindingMode.TwoWay });
            return toggle;
        }
        var live = new System.Windows.Controls.TextBlock { Foreground = (System.Windows.Media.Brush)FindResource("BrushMuted"), Margin = new Thickness(0, 0, 0, 10) };
        live.SetBinding(System.Windows.Controls.TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(KnobViewModel.HardwareText)) { Source = knob, StringFormat = "Knob box now: {0}" });
        var calibrate = new System.Windows.Controls.Button { Content = "Calibrate this knob", HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        var remove = new System.Windows.Controls.Button { Content = "Remove knob", Style = (Style)FindResource("DangerButton"), IsEnabled = _viewModel.Knobs.Count > 1, HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        System.Windows.Controls.Primitives.Popup popup = null!;

        // The groups of this menu: the real knob, what this knob does in the app, and removing it (apart, so it is not clicked by mistake)
        System.Windows.Controls.Border Line() => new() { Height = 1, Background = (System.Windows.Media.Brush)FindResource("BrushLine"), Margin = new Thickness(0, 12, 0, 12) };

        var panel = new System.Windows.Controls.StackPanel();
        panel.Children.Add(new System.Windows.Controls.TextBlock { Text = knob.LongTitle, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10), Foreground = (System.Windows.Media.Brush)FindResource("BrushText") });

        // In the compact card only the number and the slider are left, so the menu also holds the name and the targets.
        if (Compact)
        {
            var name = new System.Windows.Controls.TextBox { MinWidth = 240, Margin = new Thickness(0, 0, 0, 12), Tag = knob.DefaultName, ToolTip = "Click to name this knob, then press Enter" };
            name.SetBinding(System.Windows.Controls.TextBox.TextProperty,
                new System.Windows.Data.Binding(nameof(KnobViewModel.Name)) { Source = knob, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.LostFocus });
            panel.Children.Add(name);

            panel.Children.Add(new System.Windows.Controls.TextBlock { Text = "TARGETS", Style = (Style)FindResource("SectionLabel"), Margin = new Thickness(0, 0, 0, 6) });
            foreach (KnobTarget target in knob.Chosen.ToList())
            {
                var row = new System.Windows.Controls.Button { Content = $"✕   {target}", HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6), ToolTip = "Remove this target" };
                KnobTarget chosen = target;
                row.Click += (_, _) => { knob.ToggleTarget(chosen); panel.Children.Remove(row); };
                panel.Children.Add(row);
            }
            var add = new System.Windows.Controls.Button { Content = "+   Add target", HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) };
            // Opened after the menu has finished closing, otherwise the closing menu takes the dropdown down with it.
            add.Click += (_, _) =>
            {
                popup.IsOpen = false;
                Dispatcher.BeginInvoke(() => TargetButton.ShowFor(anchor, knob), System.Windows.Threading.DispatcherPriority.Background);
            };
            panel.Children.Add(add);
        }

        panel.Children.Add(Switch("Follow the knob box", nameof(KnobViewModel.UseHardware),
            "Off: turning the real knob does nothing; only the slider and presets move this knob. For a knob with no potentiometer, such as the microphone."));
        panel.Children.Add(Switch("Reverse direction", nameof(KnobViewModel.Reverse)));
        panel.Children.Add(live);
        panel.Children.Add(calibrate);
        panel.Children.Add(Line());
        panel.Children.Add(Switch("Keep it at this level", nameof(KnobViewModel.HoldLevel),
            "Every 2 seconds its targets are checked and set back to this level if a program changed them. For a microphone that apps keep turning down."));
        panel.Children.Add(Switch("Show on the overlay", nameof(KnobViewModel.ShowInOverlay),
            "Off: this knob is left out of the overlay. For a knob with no real knob, such as the microphone."));
        panel.Children.Add(Line());
        panel.Children.Add(remove);

        popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = anchor,
            Placement = placement,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = new System.Windows.Controls.Border
            {
                Background = (System.Windows.Media.Brush)FindResource("BrushRaised"),
                BorderBrush = (System.Windows.Media.Brush)FindResource("BrushLine"),
                BorderThickness = new Thickness(1),
                CornerRadius = (CornerRadius)FindResource("RadiusPopup"),
                Padding = new Thickness(14, 12, 14, 12),
                Child = panel,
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
        // The mouse leaves the card for the menu; what the menu hangs on stays in view until it closes.
        CardHover.SetOver(anchor, true);
        popup.Closed += (_, _) => anchor.ClearValue(CardHover.OverProperty);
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

    /// <summary>Opens the settings. Pressing it again does nothing: Home, right above, is the way back.</summary>
    private void ConnectionFix_Click(object sender, RoutedEventArgs e) => ShowHardware(ConnectionSection);

    /// <summary>Opens Settings, Hardware with one of its parts at the top of the page.</summary>
    private void ShowHardware(FrameworkElement part)
    {
        _viewModel.SettingsOpen = true;
        ShowSection("hardware");
        UpdateLayout();
        part.BringIntoView(new Rect(0, 0, 1, SettingsScroll.ViewportHeight));
    }

    /// <summary>Shows the notice on Home once the knob box has been away for a few seconds, and hides it when it is back.</summary>
    private void WatchConnection()
    {
        _noticeTimer.Stop();
        if (_viewModel.Connected) ConnectionNotice.Visibility = Visibility.Collapsed;
        else _noticeTimer.Start();
    }

    private readonly System.Windows.Threading.DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(3) };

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

    /// <summary>The sidebar's Calibrate button. Pressing it while the page is open does nothing (it would break off a calibration).</summary>
    private void Calibrate_Click(object sender, RoutedEventArgs e)
    {
        if (CalibrationPage.Visibility != Visibility.Visible) _viewModel.OpenCalibration();
    }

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
            Dialog.Tell(this, "Choose a port first", "More than one COM port is available. Choose the knob box's port under Connection, then try again.");
            return;
        }
        string? answer = Dialog.Show(this, $"Write the firmware to the knob box on {port}?",
            "It takes about half a minute. Keep the knob box plugged in until it is done.",
            new("Cancel", null), new("Flash firmware", "flash", DialogKind.Primary));
        if (answer is null) return;
        ShowHardware(FirmwareSection);   // the progress is there, also when this started on Home
        await _viewModel.FlashFirmwareAsync(port);
    }

    /// <summary>Asks once more, then stops the reminder on Home for this firmware.</summary>
    private void SkipFirmware_Click(object sender, RoutedEventArgs e)
    {
        if (Dialog.Ask(this, "Skip the new firmware?",
            "The knob box keeps working, but without what is new in this firmware. You can still flash it under Settings > Hardware. The reminder comes back when there is newer firmware.",
            "Skip"))
            _viewModel.SkipFirmware();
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

    /// <summary>Opens the presets. Pressing it again does nothing: Home, right above, is the way back.</summary>
    private void Presets_Click(object sender, RoutedEventArgs e)
    {
        CalibrationPage.Visibility = Visibility.Collapsed;
        _viewModel.SettingsOpen = false;   // presets replace the settings, so settings must not count as open
        if (_viewModel.SelectedPreset is null) _viewModel.SelectedPreset = _viewModel.Presets.FirstOrDefault();
        PresetsView.Visibility = Visibility.Visible;
        CardsView.Visibility = Visibility.Collapsed;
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
        System.Windows.Input.ModifierKeys modifiers = System.Windows.Input.Keyboard.Modifiers;
        string? gesture = HotkeyHost.FromKey(key, modifiers);
        if (gesture is null)
        {
            // Say why instead of ignoring it: such a combination would take that key away from all typing.
            if (HotkeyHost.BlocksTyping(key, modifiers)) { preset.RefuseHotkey(); e.Handled = true; }
            return;
        }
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
                .ToList();
            var rows = new List<DropdownRow>();
            foreach (var (label, group) in TargetButton.Grouped(apps))
            {
                rows.Add(DropdownRow.Header(label));
                rows.AddRange(group.Select(t => new DropdownRow(t.ToString(), false, null, () => _viewModel.AddHidden(t.Name)) { Alias = t.Name }));
            }
            string typed = Dropdown.SearchText;
            if (typed.Length > 0 && !apps.Any(t => t.Name.Equals(typed, StringComparison.OrdinalIgnoreCase) || t.ToString().Equals(typed, StringComparison.OrdinalIgnoreCase)) && !hidden.Contains(typed))
            {
                rows.Add(DropdownRow.Separator);
                rows.Add(new DropdownRow($"Add “{typed}”", false, null, () => _viewModel.AddHidden(typed)));
            }
            return rows;
        }, searchable: true);
    }

    /// <summary>The Windows colour dialog for the custom accent. The colour applies at once and can be discarded like any setting.</summary>
    /// <summary>The font picker: every installed text font, searchable, with the default first.</summary>
    private void FontPicker_Click(object sender, RoutedEventArgs e)
    {
        if (Dropdown.ConsumeClosingPress() || sender is not FrameworkElement button) return;
        Dropdown.Show(button, () =>
        {
            var rows = new List<DropdownRow> { new("Default (Segoe UI Variable)", _viewModel.FontName.Length == 0, null, () => _viewModel.FontName = "") };
            rows.AddRange(_viewModel.FontChoices.Select(name =>
                new DropdownRow(name, string.Equals(name, _viewModel.FontName, StringComparison.OrdinalIgnoreCase), null, () => _viewModel.FontName = name)));
            return rows;
        }, searchable: true);
    }

    /// <summary>Opens a link from the settings in the default browser.</summary>
    private async void CheckUpdates_Click(object sender, RoutedEventArgs e) =>
        await AppKit.Controls.Busy.Run((System.Windows.Controls.Button)sender, () => _viewModel.CheckForUpdatesAsync(quiet: false));

    private async void InstallUpdate_Click(object sender, RoutedEventArgs e) => await _viewModel.InstallUpdateAsync();

    private void ReleaseNotes_Click(object sender, RoutedEventArgs e)
    {
        string url = _viewModel.ReleasePage ?? Services.UpdateChecker.ReleasesPage;
        if (url.StartsWith("https://github.com/", StringComparison.Ordinal))
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
    }

    /// <summary>A few seconds after start (so the window is up first), look for a newer release if that is switched on.</summary>
    private void StartUpdateCheck()
    {
        if (App.IsTestRun || App.IsDev) return;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            if (_viewModel.CheckForUpdates) await _viewModel.CheckForUpdatesAsync(quiet: true);
        };
        timer.Start();
    }

    private void ShowSettingsFile_Click(object sender, RoutedEventArgs e) => Services.FileExplorer.Show(_viewModel.ConfigPath);

    private void ShowAppFolder_Click(object sender, RoutedEventArgs e) => Services.FileExplorer.Show(Services.UpdateInstaller.AppFile);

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

    /// <summary>Shows the calibration page, for this knob or the one chosen last. It replaces the knob cards, like presets and settings.</summary>
    private void OpenCalibration(KnobViewModel? knob = null)
    {
        Dropdown.Close();
        _viewModel.SettingsOpen = false;
        CardsView.Visibility = Visibility.Collapsed;
        PresetsView.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = Visibility.Collapsed;
        CalibrationPage.Visibility = Visibility.Visible;
        if (knob is null) _calibration.ShowKnobs();
        else _calibration.ShowFor(knob);
        MarkView();
    }

    /// <summary>Closing the window hides it to the tray. The tray menu's Exit really closes the app.</summary>
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        _saveWindowTimer.Stop();
        SaveWindowNow();
        // On Exit the question was asked before: once the app is shutting down, closing cannot be stopped any more.
        if (!App.IsExiting && !SettleChanges())
        {
            e.Cancel = true;
            return;
        }

        if (!App.IsExiting) App.ExitIfDev();
        if (App.IsExiting) return;
        e.Cancel = true;
        Hide();
    }

    /// <summary>Asks what to do with unsaved changes, if there are any, and does it. False when the user wants to stay.</summary>
    public bool SettleChanges()
    {
        if (!_viewModel.Dirty) return true;
        if (OwnedWindows.OfType<Dialog>().Any()) return false;   // Exit in the tray menu while a question is open
        string? answer = Dialog.Show(this, "Save your changes?", "Some changes are not saved yet.",
            new("Cancel", null), new("Discard", "discard"), new("Save", "save", DialogKind.Primary));
        if (answer is null) return false;
        if (answer == "save") _viewModel.SaveCommand.Execute(null);
        else _viewModel.RevertCommand.Execute(null);
        return true;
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
                CornerRadius = (CornerRadius)FindResource("RadiusControl"),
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
