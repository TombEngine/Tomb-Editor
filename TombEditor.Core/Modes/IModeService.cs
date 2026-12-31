namespace TombEditor.Modes;

/// <summary>
/// How the user works in the editor: the mode, the tool, the action that is under way and the split that the sector keys act on. One instance serves the whole program; the mode
/// and the tool stay when another level is opened, and each mode gets back the tool that it used last, also after a restart.
/// </summary>
/// <remarks>
/// <para>
/// A change is committed first and then announced on the messenger of the program (<see cref="ModeChangedMessage"/>, <see cref="ToolChangedMessage"/>,
/// <see cref="ActionChangedMessage"/>, <see cref="HighlightedSplitChangedMessage"/>), once per change and never for a value equal to the one before.
/// </para>
/// <para>
/// A switch of the mode and a change of the tool react before they are announced, so a recipient of the message sees the result. A switch between the 2D map and a 3D mode
/// clears the message shown to the user; a switch discards the selected sectors of the current level when
/// <see cref="Settings.InterfaceSettings.DiscardSelectionOnModeSwitch"/> is on, and selects the tool that the new mode used last; a change of the tool is remembered for the mode;
/// and both end the highlight of the sectors of the current level. When settings are applied (<see cref="Settings.SettingsAppliedMessage"/>), the tool that they keep is
/// selected again: the one of the geometry mode in the geometry mode, the one of the texturing modes in every other mode.
/// </para>
/// <para>
/// A tool of an extension (<see cref="EditorTool.ExtensionTool"/>) is not remembered: another mode leaves it, and applied settings let it be.
/// </para>
/// <para>
/// The values can be read on any thread; the changes are made on the UI thread, and the recipients run on it.
/// </para>
/// </remarks>
public interface IModeService
{
    /// <summary>Gets the mode of the editor; it starts as <see cref="EditorMode.Geometry"/>.</summary>
    EditorMode Mode { get; }

    /// <summary>Gets the tool of the editor; it starts as the tool that the geometry mode used last.</summary>
    EditorTool Tool { get; }

    /// <summary>Gets the action that the user performs, such as placing an object, or <see langword="null"/> for none.</summary>
    IEditorAction? Action { get; }

    /// <summary>Gets the highlighted split: 0 for none, 1 to <see cref="MaxSplit"/> make the sector keys act as if that number key was held down.</summary>
    int HighlightedSplit { get; }

    /// <summary>The highest split that can be highlighted.</summary>
    const int MaxSplit = 9;

    /// <summary>Switches the editor to a mode and runs the reactions of the switch, then announces it.</summary>
    /// <param name="mode">The mode.</param>
    void SwitchMode(EditorMode mode);

    /// <summary>
    /// Selects a tool, remembers it as the tool of the mode, ends the highlight of the sectors and announces it. A tool with the same type, grid size and texture fixer as the
    /// selected one changes nothing.
    /// </summary>
    /// <param name="tool">The tool; the service keeps the instance, so do not change it afterwards.</param>
    void SelectTool(EditorTool tool);

    /// <summary>Selects the tool that a mode used last, as kept in the settings.</summary>
    /// <param name="mode">The mode; the modes that texture faces and the 2D map share one tool.</param>
    void RestoreTool(EditorMode mode);

    /// <summary>Sets the action that the user performs; an action equal to the one under way changes nothing.</summary>
    /// <param name="action">The action, or <see langword="null"/> to end the one under way.</param>
    void SetAction(IEditorAction? action);

    /// <summary>Sets the highlighted split.</summary>
    /// <param name="split">0 for none, or 1 to <see cref="MaxSplit"/>.</param>
    /// <exception cref="System.ArgumentOutOfRangeException">The split is below 0 or above <see cref="MaxSplit"/>.</exception>
    void HighlightSplit(int split);
}
