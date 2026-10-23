using System.Windows;
using System.Windows.Controls;
using MavcNg.App.ViewModels;

// WinForms is imported implicitly; these names exist in both libraries.
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using ContextMenu = System.Windows.Controls.ContextMenu;

namespace MavcNg.App;

/// <summary>
/// The card's target picker. One click opens a menu of every choice with checkmarks. Each click on a choice
/// adds or removes it, so one knob can control several apps or devices at once.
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
                IsChecked = knob.Chosen.Contains(choice),
            };
            item.Click += (_, _) => knob.ToggleTarget(choice);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}
