#nullable enable

using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace TombLib.WPF;

/// <summary>
/// Attached property for a text that a screen reader speaks when it changes, wherever the keyboard focus is. <see cref="AutomationProperties.LiveSettingProperty"/> alone only says how urgent the text is: WPF does not tell of the change by itself.
/// </summary>
public static class LiveText
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(LiveText), new PropertyMetadata(string.Empty, HandleTextChanged));

    public static string GetText(DependencyObject element) => (string)element.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string value) => element.SetValue(TextProperty, value);

    /// <summary>Lets a screen reader speak a text that it would not hear of, once.</summary>
    /// <param name="element">The element with the text, which has a live setting.</param>
    public static void Announce(UIElement element)
    {
        if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            UIElementAutomationPeer.CreatePeerForElement(element)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private static void HandleTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBlock block)
            return;

        block.Text = (string?)e.NewValue ?? string.Empty;

        if (block.Text.Length > 0)
            Announce(block);
    }
}
