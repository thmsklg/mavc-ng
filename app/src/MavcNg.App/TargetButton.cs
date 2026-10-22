using System.Windows;
using System.Windows.Controls;
using MavcNg.App.ViewModels;

// WinForms is imported implicitly; these names exist in both libraries.
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using ContextMenu = System.Windows.Controls.ContextMenu;

namespace MavcNg.App;

/// <summary>
/// The card's target picker: one click opens a menu with every choice, and picking one sets the knob's target.
/// A menu is used instead of a ComboBox, because the ComboBox popup needed several clicks to open.
/// </summary>
public sealed class TargetButton : Button
{
    public TargetButton()
    {
        Click += (_, _) => ShowMenu();
    }

    private void ShowMenu()
    {
        if (DataContext is not KnobViewModel knob) return;

        var menu = new ContextMenu { PlacementTarget = this, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var option in knob.Options)
        {
            var choice = option;
            var item = new MenuItem
            {
                Header = choice.ToString(),
                IsCheckable = true,
                IsChecked = choice == knob.SelectedTarget,
            };
            item.Click += (_, _) => knob.SelectedTarget = choice;
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}
