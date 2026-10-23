using System.Collections.ObjectModel;
using MavcNg.Core.Knobs;

namespace MavcNg.App.ViewModels;

/// <summary>Anything that has targets: a knob card, or a volume preset. The target picker works with both.</summary>
public interface ITargetHolder
{
    /// <summary>Every target that can be chosen.</summary>
    ObservableCollection<KnobTarget> Options { get; }

    /// <summary>The targets currently chosen.</summary>
    IReadOnlyList<KnobTarget> Chosen { get; }

    /// <summary>Adds the target if it is not chosen yet, removes it if it is.</summary>
    void ToggleTarget(KnobTarget target);
}
