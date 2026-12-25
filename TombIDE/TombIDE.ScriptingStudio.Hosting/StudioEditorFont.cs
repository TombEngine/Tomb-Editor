namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The font of the script editors of a studio, as the settings of the project and of the user have it.
/// </summary>
/// <param name="Family">The name of the font family.</param>
/// <param name="Size">The size in device-independent units.</param>
public sealed record StudioEditorFont(string Family, double Size);
