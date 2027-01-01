using System.Windows;

namespace MavcNg.App;

/// <summary>
/// Tells everything inside a knob card that the mouse is over the card. The card's style sets <c>Over</c> and its parts inherit
/// it, so a button can show itself only then, however deep it sits in the card.
/// </summary>
public static class CardHover
{
    public static readonly DependencyProperty OverProperty = DependencyProperty.RegisterAttached(
        "Over", typeof(bool), typeof(CardHover), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetOver(DependencyObject element) => (bool)element.GetValue(OverProperty);

    public static void SetOver(DependencyObject element, bool value) => element.SetValue(OverProperty, value);
}
