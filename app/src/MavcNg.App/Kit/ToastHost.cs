using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
// Explicit names: an app that also uses WinForms has these twice
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace HouseStyle.Controls;

/// <summary>
/// Notes in the bottom-right corner of the screen, drawn by the app itself: not Windows notifications, so they ignore
/// the user's notification settings and make no sound. Each card slides in from the right edge and out again, up to
/// four stack upwards. The host window never takes focus and has no taskbar button. Text in the past tense
/// ("Moved 4 files"). As big as the app (<see cref="Scaling"/>), as far as the screen has room. Safe to call from any thread.
/// </summary>
public static class Toasts
{
    public const int MaxCards = 4;
    const double CardWidth = 340;
    const double ShadowRoom = 14;
    internal static readonly Duration Slide = new(TimeSpan.FromMilliseconds(250));

    static readonly List<ToastHandle> Open = new();
    static HostWindow? _host;

    /// <summary>
    /// Shows a card. <paramref name="milliseconds"/> 0 keeps it until <see cref="ToastHandle.Close"/>. The optional
    /// button (secondary style) calls <paramref name="onAction"/> and closes the card.
    /// </summary>
    public static ToastHandle Show(string text, string? title = null, int milliseconds = 4500, string? actionLabel = null, Action? onAction = null)
    {
        var dispatcher = Application.Current.Dispatcher;
        return dispatcher.CheckAccess()
            ? ShowOnUi(text, title, milliseconds, actionLabel, onAction)
            : dispatcher.Invoke(() => ShowOnUi(text, title, milliseconds, actionLabel, onAction));
    }

    /// <summary>
    /// The card without showing it (raised fill, 1 px line, radius 10, soft shadow on its own shape behind), for a
    /// headless screenshot or a preview. Put it in a window of the app so it takes the theme.
    /// </summary>
    public static FrameworkElement CreateCard(string text, string? title = null, string? actionLabel = null, Action? onAction = null) =>
        Build(text, title, actionLabel, onAction, out _, out _);

    static ToastHandle ShowOnUi(string text, string? title, int milliseconds, string? actionLabel, Action? onAction)
    {
        while (Open.Count >= MaxCards) Open[0].Close();

        ToastHandle? handle = null;
        var root = Build(text, title, actionLabel, () =>
        {
            onAction?.Invoke();
            handle?.Close();
        }, out var textBlock, out var slide);
        handle = new ToastHandle(root, textBlock, slide, milliseconds);

        Open.Add(handle);
        _host ??= new HostWindow();
        _host.Stack.Children.Add(root);
        _host.Fit();
        if (!_host.IsVisible) _host.Show();
        handle.SlideIn();
        return handle;
    }

    static FrameworkElement Build(string text, string? title, string? actionLabel, Action? onAction, out TextBlock textBlock, out TranslateTransform slide)
    {
        var body = new StackPanel();
        if (!string.IsNullOrEmpty(title))
        {
            var heading = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2) };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "BrushText");
            body.Children.Add(heading);
        }
        textBlock = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        textBlock.SetResourceReference(TextBlock.ForegroundProperty, "BrushText");
        body.Children.Add(textBlock);
        if (!string.IsNullOrEmpty(actionLabel))
        {
            var button = new Button { Content = actionLabel, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
            button.Click += (_, _) => onAction?.Invoke();
            body.Children.Add(button);
        }

        // Shadow on a shape of its own behind the card: a DropShadowEffect on the card would turn its text into a bitmap.
        var shadow = new Border { IsHitTestVisible = false, Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Direction = 270, Opacity = 0.35, Color = Colors.Black } };
        shadow.SetResourceReference(Border.BackgroundProperty, "BrushRaised");
        shadow.SetResourceReference(Border.CornerRadiusProperty, "RadiusPopup");

        var card = new Border { Padding = new Thickness(14, 12, 14, 12), BorderThickness = new Thickness(1), Child = body };
        card.SetResourceReference(Border.BackgroundProperty, "BrushRaised");
        card.SetResourceReference(Border.CornerRadiusProperty, "RadiusPopup");
        card.SetResourceReference(Border.BorderBrushProperty, "BrushLine");

        slide = new TranslateTransform();
        var root = new Grid { Width = CardWidth + 2 * ShadowRoom, Margin = new Thickness(0), RenderTransform = slide, Focusable = false };
        shadow.Margin = new Thickness(ShadowRoom);
        card.Margin = new Thickness(ShadowRoom);
        root.Children.Add(shadow);
        root.Children.Add(card);
        root.SetResourceReference(TextElement.FontFamilyProperty, "FontText");
        TextElement.SetFontSize(root, 13);
        return root;
    }

    internal static void Remove(ToastHandle handle)
    {
        Open.Remove(handle);
        _host?.Stack.Children.Remove(handle.Root);
        if (Open.Count == 0)
        {
            _host?.Close();
            _host = null;
        }
    }

    /// <summary>One transparent, topmost window in the corner of the primary work area that holds the cards.</summary>
    sealed class HostWindow : Window
    {
        const int GwlExStyle = -20;
        const int WsExToolWindow = 0x80;
        const int WsExNoActivate = 0x08000000;

        public StackPanel Stack { get; } = new() { VerticalAlignment = VerticalAlignment.Bottom };

        public HostWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            Focusable = false;
            SizeToContent = SizeToContent.Height;
            Content = Stack;
            SourceInitialized += (_, _) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                SetWindowLong(hwnd, GwlExStyle, GetWindowLong(hwnd, GwlExStyle) | WsExToolWindow | WsExNoActivate);
            };
            SizeChanged += (_, _) => Place();
            Loaded += (_, _) => Place();
        }

        /// <summary>Puts the app's size on the cards, as far as the screen has room for it.</summary>
        public void Fit()
        {
            const double cardWidth = CardWidth + 2 * ShadowRoom;
            double scale = Math.Min(Scaling.Current() / 100.0, SystemParameters.WorkArea.Width / cardWidth);
            Stack.LayoutTransform = new ScaleTransform(scale, scale);
            Width = cardWidth * scale;
        }

        // Bottom-right of the primary work area, so the stack grows upwards and clears the taskbar.
        void Place()
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - Width;
            Top = area.Bottom - ActualHeight;
            // big cards: the oldest makes room before the stack grows past the top
            if (ActualHeight > area.Height && Open.Count > 1) Open[0].Close();
        }

        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    }
}

/// <summary>A card on screen. All members may be called from any thread.</summary>
public sealed class ToastHandle
{
    readonly TextBlock _text;
    readonly TranslateTransform _slide;
    readonly DispatcherTimer? _timer;
    bool _closing;

    internal ToastHandle(FrameworkElement root, TextBlock text, TranslateTransform slide, int milliseconds)
    {
        Root = root;
        _text = text;
        _slide = slide;
        if (milliseconds > 0)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            _timer.Tick += (_, _) => Close();
            _timer.Start();
        }
    }

    internal FrameworkElement Root { get; }

    /// <summary>Changes the text, for a toast kept open (a live countdown).</summary>
    public void Update(string text) => OnUi(() => _text.Text = text);

    /// <summary>Slides the card out. Does nothing when it is already going.</summary>
    public void Close() => OnUi(() =>
    {
        if (_closing) return;
        _closing = true;
        _timer?.Stop();
        Animate(0, Root.Width, 1, 0, () => Toasts.Remove(this));
    });

    internal void SlideIn() => Animate(Root.Width, 0, 0, 1, null);

    void Animate(double fromX, double toX, double fromOpacity, double toOpacity, Action? done)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var move = new DoubleAnimation(fromX, toX, Toasts.Slide) { EasingFunction = ease };
        var fade = new DoubleAnimation(fromOpacity, toOpacity, Toasts.Slide) { EasingFunction = ease };
        if (done != null) move.Completed += (_, _) => done();
        _slide.BeginAnimation(TranslateTransform.XProperty, move);
        Root.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    static void OnUi(Action action)
    {
        var dispatcher = Application.Current.Dispatcher;
        if (dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action);
    }
}
