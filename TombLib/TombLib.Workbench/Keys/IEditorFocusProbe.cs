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
}
