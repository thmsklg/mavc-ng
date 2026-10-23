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
        if (DataContext is ITargetHolder) Dropdown.Show(this, BuildRows, searchable: true);
    }

    private IEnumerable<DropdownRow> BuildRows()
    {
        var rows = new List<DropdownRow>();
        if (DataContext is not ITargetHolder knob) return rows;
        foreach (KnobTarget option in knob.Options)
        {
            KnobTarget choice = option;
            if (knob.Chosen.Contains(choice)) continue;
            rows.Add(new DropdownRow(choice.ToString(), false, null, () => knob.ToggleTarget(choice)));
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
