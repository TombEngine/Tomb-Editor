using System.Windows;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Puts text on the clipboard of the system: a seam, so the tests of the Script Catalog do not touch the clipboard of the user.
/// </summary>
internal interface ITextClipboard
{
	/// <summary>
	/// Puts text on the clipboard.
	/// </summary>
	/// <param name="text">The text.</param>
	void SetText(string text);
}

/// <summary>
/// The clipboard of Windows.
/// </summary>
internal sealed class WindowsTextClipboard : ITextClipboard
{
	/// <inheritdoc/>
	public void SetText(string text)
		=> Clipboard.SetText(text);
}
