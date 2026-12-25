namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// The font of the script editors of a project, for a page that shows a text of the user in it.
/// </summary>
/// <param name="Family">The name of the font family.</param>
/// <param name="Size">The size in device-independent units.</param>
public sealed record EditorFont(string Family, double Size)
{
	/// <summary>Gets the font that the script editors start with, for a project without a studio.</summary>
	public static EditorFont Default { get; } = new("Consolas", 16.0);
}
