using ICSharpCode.AvalonEdit.Document;
using System;

namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// What the studio keeps of a place that it reported to its host: an anchor in the text of the document, which moves with every edit above it, and the line and column that the anchor had last,
/// which stay when the anchor is no use any more (the document was closed, the line of the place was deleted, the studio was made again). The host holds the token without looking inside and
/// gives it back when the user goes back to the place.
/// </summary>
internal sealed class PlaceToken
{
	private TextAnchor? _anchor;

	/// <summary>
	/// Initializes a new instance of the <see cref="PlaceToken"/> class.
	/// </summary>
	/// <param name="owner">The service that made the token; a token of another one (the studio was made again) is not resolved, only its line is used.</param>
	/// <param name="document">The full path of the document.</param>
	/// <param name="textDocument">The text that the anchor lives in.</param>
	/// <param name="offset">The offset of the place.</param>
	public PlaceToken(object owner, string document, TextDocument textDocument, int offset)
	{
		Owner = owner;
		Document = document;
		TextDocument = textDocument;

		_anchor = textDocument.CreateAnchor(Math.Clamp(offset, 0, textDocument.TextLength));

		Line = _anchor.Line;
		Column = _anchor.Column;
	}

	/// <summary>Gets the service that made the token.</summary>
	public object Owner { get; }

	/// <summary>Gets the full path of the document.</summary>
	public string Document { get; }

	/// <summary>Gets the text that the anchor lives in.</summary>
	public TextDocument TextDocument { get; }

	/// <summary>Gets a value indicating whether the anchor still follows the text: the document is open and the line of the place was not deleted.</summary>
	public bool IsLive => _anchor is { IsDeleted: false };

	/// <summary>Gets the one-based line that the place had last.</summary>
	public int Line { get; private set; }

	/// <summary>Gets the one-based column that the place had last.</summary>
	public int Column { get; private set; }

	/// <summary>
	/// Reads the line and the column from the anchor, so that they are what the place is now.
	/// </summary>
	/// <returns><see langword="true"/> when the anchor is live and <see cref="Line"/> and <see cref="Column"/> are current; <see langword="false"/> when they are the last that were read.</returns>
	public bool Refresh()
	{
		if (_anchor is not { IsDeleted: false } anchor)
			return false;

		Line = anchor.Line;
		Column = anchor.Column;

		return true;
	}

	/// <summary>
	/// Lets go of the anchor and keeps the line and the column that it had: the document is closed, and the place is its line from now on.
	/// </summary>
	public void Detach()
	{
		_ = Refresh();

		_anchor = null;
	}
}
