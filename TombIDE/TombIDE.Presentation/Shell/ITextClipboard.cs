namespace TombIDE.Presentation.Shell;

/// <summary>
/// Puts text on the clipboard of the user (Copy Full Path of the Game page). The WPF layer implements it; a test records the text.
/// </summary>
public interface ITextClipboard
{
	/// <summary>
	/// Puts the text on the clipboard. A clipboard that another program holds for the moment is not an error of the caller: the text is not copied.
	/// </summary>
	/// <param name="text">The text.</param>
	void SetText(string text);
}
