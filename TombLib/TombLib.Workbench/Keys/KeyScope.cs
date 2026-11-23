namespace TombLib.Workbench.Keys;

/// <summary>
/// Where a key binding is live: in the editor tier only, or in the global tier as well.
/// </summary>
public enum KeyScope
{
    /// <summary>The shortcut works wherever the keyboard focus is in the window, a non-editor control included.</summary>
    Global,

    /// <summary>The shortcut works only while an editor has the keyboard focus, so a text box elsewhere keeps its own keys.</summary>
    Editor
}
