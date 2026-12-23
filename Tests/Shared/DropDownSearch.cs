using System;
using System.Windows.Input;
using System.Windows.Threading;
using DarkUI.WPF.CustomControls;

namespace TestSupport;

/// <summary>Searches in a <see cref="SearchableComboBox"/> of a shown window as a person does.</summary>
internal static class DropDownSearch
{
    /// <summary>Opens the list, searches for a text and takes the first match with the arrow key and Enter, which closes the list.</summary>
    /// <param name="list">The list.</param>
    /// <param name="text">The text to search for.</param>
    public static void TakeMatch(this SearchableComboBox list, string text)
    {
        list.IsDropDownOpen = true;
        Settle();
        list.SearchText = text;

        SearchBox box = list.SearchTextBox ?? throw new InvalidOperationException("The list has no search box.");

        _ = SyntheticKeyEvents.Press(box, Key.Down);
        _ = SyntheticKeyEvents.Press(box, Key.Enter);
        Settle();
    }

    private static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
}
