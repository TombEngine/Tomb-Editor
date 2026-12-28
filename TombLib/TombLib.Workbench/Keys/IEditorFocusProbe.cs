namespace TombLib.Workbench.Keys;

/// <summary>
/// Tells the key dispatch whether an editor has the keyboard focus, which opens the editor tier of the key bindings.
/// </summary>
/// <remarks>
/// The neutral workbench cannot see the control tree, so the UI half supplies the probe: the WPF half marks the editor
/// controls and asks the keyboard focus. The dispatcher asks it for every stroke, so an implementation must be cheap.
/// </remarks>
public interface IEditorFocusProbe
{
    /// <summary>Gets a value that tells whether the keyboard focus is inside an editor surface now.</summary>
    bool IsEditorFocused { get; }

    /// <summary>
    /// Gets a value that tells whether the user can type text where the keyboard focus is now, so the text keeps its own keys. Only the commands that are declared
    /// <see cref="KeyScope.OutsideText"/> ask for it.
    /// </summary>
    bool IsTextFocused => false;
}
