using System.Windows;
using System.Windows.Controls;
using MavcNg.App.ViewModels;
using MavcNg.Core.Knobs;

// WinForms is imported implicitly; these names exist in both libraries.
using Button = System.Windows.Controls.Button;

namespace MavcNg.App;

/// <summary>
/// The card's target picker. One click opens a list of every choice with ticks. Each click on a choice
/// adds or removes it, so one knob can control several apps or devices at once.
/// </summary>
public sealed class TargetButton : Button
{
    public TargetButton()
    {
        HouseStyle.Themes.Press.SetSize(this, 1);   // a dropdown stays still when pressed
        Click += (_, _) => { if (!Dropdown.ConsumeClosingPress()) ShowMenu(); };
    }

    private void ShowMenu()
    {
        if (DataContext is ITargetHolder holder) ShowFor(this, holder);
    }

    /// <summary>Opens the target list under owner for a knob or preset. Also used by a card's three-dot menu.</summary>
    public static void ShowFor(FrameworkElement owner, ITargetHolder holder) =>
        Dropdown.Show(owner, () => BuildRows(holder), searchable: true);

    // What is running comes first: that is what a knob is nearly always given. The long list of closed apps comes last.
    private static readonly (string Label, Func<KnobTarget, bool> Belongs)[] Groups =
    {
        ("Running apps", t => t.Kind is TargetKind.Application && AppPresence.IsRunning(t)),
        ("Functions", t => t.Kind is TargetKind.Focused or TargetKind.OtherApps),
        ("Output", t => t.Kind is TargetKind.Master),
        ("Input", t => t.Kind is TargetKind.Microphone or TargetKind.AllMicrophones),
        ("Apps not running", t => t.Kind is TargetKind.Application && !AppPresence.IsRunning(t)),
    };

    /// <summary>The choices under their labels, in the order of the list; labels without a choice are left out.</summary>
    public static IReadOnlyList<(string Label, IReadOnlyList<KnobTarget> Targets)> Grouped(IEnumerable<KnobTarget> options)
    {
        var all = options.ToList();
        return Groups.Select(g => (g.Label, (IReadOnlyList<KnobTarget>)all.Where(g.Belongs).ToList())).Where(g => g.Item2.Count > 0).ToList();
    }

    private static IEnumerable<DropdownRow> BuildRows(ITargetHolder knob)
    {
        var rows = new List<DropdownRow>();
        // A preset can also take whole knobs: they come first, ticked when chosen.
        // A preset shows its chosen targets ticked (click again to remove); a knob card hides them (it has bubbles).
        bool preset = knob is IKnobPicker;
        if (knob is IKnobPicker picker && picker.KnobChoices.Count > 0)
        {
            rows.Add(DropdownRow.Header("Knobs"));
            for (int i = 0; i < picker.KnobChoices.Count; i++)
            {
                int index = i;
                rows.Add(new DropdownRow(picker.KnobChoices[i].LongTitle, picker.HasKnob(i), null, () => picker.ToggleKnob(index)));
            }
        }
        foreach ((string label, IReadOnlyList<KnobTarget> group) in Grouped(knob.Options.Where(o => preset || !knob.Chosen.Contains(o))))
        {
            rows.Add(DropdownRow.Header(label));
            foreach (KnobTarget option in group)
            {
                KnobTarget choice = option;
                rows.Add(new DropdownRow(choice.ToString(), knob.Chosen.Contains(choice), null, () => knob.ToggleTarget(choice)) { Alias = choice.Name });
            }
        }

        return rows;
    }
}
