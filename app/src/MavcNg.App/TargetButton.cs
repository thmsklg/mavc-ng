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
        Click += (_, _) => { if (!Dropdown.ConsumeClosingPress()) ShowMenu(); };
    }

    private void ShowMenu()
    {
        if (DataContext is ITargetHolder holder) ShowFor(this, holder);
    }

    /// <summary>Opens the target list under owner for a knob or preset. Also used by a card's three-dot menu.</summary>
    public static void ShowFor(FrameworkElement owner, ITargetHolder holder) =>
        Dropdown.Show(owner, () => BuildRows(holder), searchable: true);

    private static readonly (string Label, Func<KnobTarget, bool> Belongs)[] Groups =
    {
        ("Functions", t => t.Kind is TargetKind.Focused or TargetKind.OtherApps),
        ("Input", t => t.Kind is TargetKind.Microphone or TargetKind.AllMicrophones),
        ("Output", t => t.Kind is TargetKind.Master),
        ("Apps", t => t.Kind is TargetKind.Application),
    };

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
        // Grouped under small labels: functions, input, output, then the apps.
        foreach ((string label, Func<KnobTarget, bool> belongs) in Groups)
        {
            var group = knob.Options.Where(o => belongs(o) && (preset || !knob.Chosen.Contains(o))).ToList();
            if (group.Count == 0) continue;
            rows.Add(DropdownRow.Header(label));
            foreach (KnobTarget option in group)
            {
                KnobTarget choice = option;
                rows.Add(new DropdownRow(choice.ToString(), knob.Chosen.Contains(choice), null, () => knob.ToggleTarget(choice)));
            }
        }

        // Apps that started playing sound after MAVC-NG opened only show up after a refresh.
        rows.Add(DropdownRow.Separator);
        rows.Add(new DropdownRow("Refresh list", false, null, () =>
        {
            if (System.Windows.Application.Current.MainWindow?.DataContext is MainViewModel vm) vm.RefreshAppsCommand.Execute(null);
        }, KeepOpen: true));
        return rows;
    }
}
