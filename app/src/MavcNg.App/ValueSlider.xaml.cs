using System.Globalization;
using System.Windows;
using UserControl = System.Windows.Controls.UserControl;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Key = System.Windows.Input.Key;

namespace MavcNg.App;

/// <summary>
/// A slider with a value box beside it. The slider is for quick moves, the box is for an exact number.
/// Both stay in step, and values outside the range are clamped.
/// </summary>
public partial class ValueSlider : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(ValueSlider),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(ValueSlider), new PropertyMetadata(0.0));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(ValueSlider), new PropertyMetadata(100.0));
    public static readonly DependencyProperty TickFrequencyProperty = DependencyProperty.Register(nameof(TickFrequency), typeof(double), typeof(ValueSlider), new PropertyMetadata(1.0));
    public static readonly DependencyProperty DecimalsProperty = DependencyProperty.Register(nameof(Decimals), typeof(int), typeof(ValueSlider), new PropertyMetadata(0, OnValueChanged));
    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(nameof(Unit), typeof(string), typeof(ValueSlider), new PropertyMetadata(""));
    public static readonly DependencyProperty SliderWidthProperty = DependencyProperty.Register(nameof(SliderWidth), typeof(double), typeof(ValueSlider), new FrameworkPropertyMetadata(240.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>The value a double-click on the slider goes back to. Not set: a double-click does nothing.</summary>
    public static readonly DependencyProperty DefaultValueProperty = DependencyProperty.Register(nameof(DefaultValue), typeof(double?), typeof(ValueSlider),
        new PropertyMetadata(null, (d, _) => ((ValueSlider)d).ShowTip()));

    /// <summary>
    /// The slider is SliderWidth wide when there is room for it, and shorter (never under 60 px) when there is not, so
    /// the control fits a narrow page. The box beside it always keeps its size.
    /// </summary>
    protected override System.Windows.Size MeasureOverride(System.Windows.Size constraint)
    {
        double room = double.IsInfinity(constraint.Width) ? SliderWidth : constraint.Width - 125;
        Bar.Width = Math.Max(60, Math.Min(SliderWidth, room));
        return base.MeasureOverride(constraint);
    }

    /// <summary>
    /// The mouse wheel is for the page here (SmoothScroll has already seen it), never for the value: a setting would
    /// change by accident while scrolling past, or at the end of the page.
    /// </summary>
    protected override void OnPreviewMouseWheel(System.Windows.Input.MouseWheelEventArgs e) => e.Handled = true;

    /// <summary>Width of the slider part when there is room. The box beside it keeps its size.</summary>
    public double SliderWidth { get => (double)GetValue(SliderWidthProperty); set => SetValue(SliderWidthProperty, value); }

    /// <summary>Raised whenever Value changes, from the slider, the box or code.</summary>
    public event EventHandler? ValueChanged;

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double TickFrequency { get => (double)GetValue(TickFrequencyProperty); set => SetValue(TickFrequencyProperty, value); }
    public int Decimals { get => (int)GetValue(DecimalsProperty); set => SetValue(DecimalsProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public double? DefaultValue { get => (double?)GetValue(DefaultValueProperty); set => SetValue(DefaultValueProperty, value); }

    private bool _writing;

    public ValueSlider()
    {
        InitializeComponent();
        Loaded += (_, _) => { ShowValue(); ShowTip(); };
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var slider = (ValueSlider)d;
        slider.ShowValue();
        if (e.Property == ValueProperty) slider.ValueChanged?.Invoke(slider, EventArgs.Empty);
    }

    /// <summary>Puts the current value into the box, unless the user is typing in it.</summary>
    private void ShowValue()
    {
        if (!IsLoaded || Entry.IsKeyboardFocusWithin) return;
        Entry.Text = Text(Value);
    }

    private string Text(double value) => value.ToString("F" + Decimals, CultureInfo.CurrentCulture);

    private void ShowTip() => Bar.ToolTip = DefaultValue is { } value ? $"Double-click to go back to {Text(value)}{(Unit is "" or "%" ? "" : " ")}{Unit}" : null;

    /// <summary>Puts the value back to its default, if it has one.</summary>
    public void Reset()
    {
        if (DefaultValue is { } value) Value = value;
    }

    private void Bar_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || DefaultValue is null) return;
        e.Handled = true;   // or the second click would start to drag the slider away again
        Reset();
    }

    private void Bar_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_writing) return;
        _writing = true;
        Value = Math.Round(e.NewValue, Decimals);
        _writing = false;
        ShowValue();
    }

    private void Entry_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { ApplyEntry(); e.Handled = true; }
        else if (e.Key == Key.Escape) { ShowValue(); e.Handled = true; }
    }

    private void Entry_LostFocus(object sender, RoutedEventArgs e) => ApplyEntry();

    /// <summary>Reads the typed number, clamps it to the range, and shows the result.</summary>
    private void ApplyEntry()
    {
        if (!double.TryParse(Entry.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double typed))
        {
            ShowValue();
            return;
        }
        Value = Math.Clamp(Math.Round(typed, Decimals), Minimum, Maximum);
        ShowValue();
    }
}
