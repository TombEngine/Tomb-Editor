using System.Windows.Input;

namespace TombLib.Workbench.Wpf.Input;

/// <summary>
/// Reads the key that a key-down event is of, for host code that checks the key of an event directly (the Escape that abandons a chord, the keys of a gate).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="KeyEventArgs.Key"/> is not the key that was pressed in two cases: with Alt held WPF reports <see cref="Key.System"/> and carries the key in <see cref="KeyEventArgs.SystemKey"/>,
/// and while an accent is pending (a dead key was pressed and no character has been typed yet) it reports <see cref="Key.DeadCharProcessed"/> for every key and carries the key in
/// <see cref="KeyEventArgs.DeadCharProcessedKey"/>. A check of <c>e.Key == Key.Escape</c> then misses an Escape pressed with an accent pending, and so would a check for any other key.
/// </para>
/// <para>
/// <b>Temporary.</b> The Toolkit adds <c>KeyEventArgsExtensions.GetPressedKey(e)</c> for this in a package that is not in <c>Libs/Nickelony</c> yet (DECISIONS H.24). This method is the local equivalent;
/// replace its body with a call to <c>GetPressedKey</c> when the package lands, and delete it once its callers call that.
/// </para>
/// </remarks>
public static class PressedKey
{
    /// <summary>
    /// Gets the key that a key-down event is of.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <returns>The key of the system key or of the key that an accent processed, or <see cref="KeyEventArgs.Key"/> for any other press.</returns>
    public static Key Get(KeyEventArgs e)
        => e.Key == Key.DeadCharProcessed ? e.DeadCharProcessedKey : e.Key == Key.System ? e.SystemKey : e.Key;
}
