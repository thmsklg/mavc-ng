namespace MavcNg.App.ViewModels;

/// <summary>One knob's row in the hardware table: the knob, and the pin chosen for it (empty when it has none yet).</summary>
public sealed class PinRow
{
    private readonly Action<int, string> _choose;
    private string _pin;

    public PinRow(KnobViewModel knob, int input, string pin, Action<int, string> choose)
    {
        Knob = knob;
        Input = input;
        _pin = pin;
        _choose = choose;
    }

    public KnobViewModel Knob { get; }

    /// <summary>Which input of the knob box moves this knob. Pins belong to inputs, not to the numbers shown.</summary>
    public int Input { get; }

    /// <summary>The input behind the knob at a place on screen: counted from the other end when the order is reversed.</summary>
    public static int InputOf(int knob, int count, bool reversed) => reversed ? count - 1 - knob : knob;

    /// <summary>The pin number as text. Choosing another one sends it to the knob box.</summary>
    public string Pin
    {
        get => _pin;
        set
        {
            if (value == _pin) return;
            _pin = value;
            _choose(Input, value);
        }
    }
}
