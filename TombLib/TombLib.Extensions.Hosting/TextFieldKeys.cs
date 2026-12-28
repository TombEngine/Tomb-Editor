using Nickelony.Toolkit.KeyBindings;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// The keys that a program needs for typing, when the keys of its commands work in the whole window.
/// </summary>
public static class TextFieldKeys
{
    /// <summary>
    /// Tells whether a command can start with a key that an extension would like: one with Ctrl or Alt that a text field does not use, or a function key. Any other key would not reach a text field.
    /// </summary>
    /// <param name="stroke">The key.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    public static bool LeaveFree(KeyStroke stroke)
        => stroke.Key is >= KeyCode.F1 and <= KeyCode.F24
            || stroke.Modifiers.HasFlag(KeyModifiers.Alt)
            || (stroke.Modifiers.HasFlag(KeyModifiers.Control) && !IsUsed(stroke));

    // Shift extends the selection of the text with the keys that move the cursor, and has no use with the letters.
    private static bool IsUsed(KeyStroke stroke) => stroke.Key switch
    {
        KeyCode.A or KeyCode.C or KeyCode.V or KeyCode.X or KeyCode.Y or KeyCode.Z => stroke.Modifiers is KeyModifiers.Control,
        KeyCode.Left or KeyCode.Right or KeyCode.Up or KeyCode.Down or KeyCode.Home or KeyCode.End or KeyCode.Insert or KeyCode.Delete or KeyCode.Backspace => true,
        _ => false
    };
}
