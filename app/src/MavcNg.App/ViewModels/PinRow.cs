namespace MavcNg.App.ViewModels;

/// <summary>One knob's row on the pin list: its name, and the pin chosen for it (empty when it has none yet).</summary>
public sealed class PinRow
{
    private readonly Action<int, string> _choose;
    private string _pin;

    public PinRow(int index, string pin, Action<int, string> choose)
    {
        Index = index;
        _pin = pin;
        _choose = choose;
    }

    public int Index { get; }

    public string Label => $"Knob {Index + 1}";

    /// <summary>The pin number as text. Choosing another one sends it to the knob box.</summary>
    public string Pin
    {
        get => _pin;
        set
        {
            if (value == _pin) return;
            _pin = value;
            _choose(Index, value);
        }
    }
}
