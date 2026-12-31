using ICSharpCode.AvalonEdit.Document;
using System;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// What the studio keeps of a place that it reported to its host: an anchor in the text of the document, which moves with every edit above it, and the line and column that the anchor had last,
/// which stay when the anchor is no use any more (the document was closed, the studio was made again). A place whose line is deleted moves to the start of the deleted text. The host holds the
/// token without looking inside and gives it back when the user goes back to the place.
/// </summary>
/// <remarks>
/// The host keeps tokens as long as its history holds them, which can be longer than the studio lives. A token therefore holds no reference to the studio: its owner is an identity that the studio
/// made for itself, and the text is let go of with the anchor when the token is detached (the document closed, or the studio stopped).
/// </remarks>
internal sealed class PlaceToken : IStudioPlaceToken
{
	private TextAnchor? _anchor;

	/// <summary>
	/// Initializes a new instance of the <see cref="PlaceToken"/> class.
	/// </summary>
	/// <param name="owner">The identity of the studio that made the token (not the studio itself); a token of another one is not resolved, only its line is used.</param>
	/// <param name="document">The full path of the document.</param>
	/// <param name="textDocument">The text that the anchor lives in.</param>
	/// <param name="offset">The offset of the place.</param>
	public PlaceToken(object owner, string document, TextDocument textDocument, int offset)
	{
		Owner = owner;
		Document = document;
		TextDocument = textDocument;

		_anchor = textDocument.CreateAnchor(Math.Clamp(offset, 0, textDocument.TextLength));
		_anchor.SurviveDeletion = true;

		Line = _anchor.Line;
		Column = _anchor.Column;
	}

	/// <summary>Gets the identity of the studio that made the token.</summary>
	public object Owner { get; }

	/// <summary>Gets the full path of the document.</summary>
	public string Document { get; }

	/// <summary>Gets the text that the anchor lives in, or <see langword="null"/> once the token let go of it.</summary>
	public TextDocument? TextDocument { get; private set; }

	/// <summary>Gets a value indicating whether the anchor still follows the text: the document is open and the token was not detached.</summary>
	public bool IsLive => _anchor is { IsDeleted: false };

	/// <summary>Gets the one-based line that the place had last.</summary>
	public int Line { get; private set; }

	/// <summary>Gets the one-based column that the place had last.</summary>
	public int Column { get; private set; }

	/// <inheritdoc/>
	public int CurrentLine
	{
		get
		{
			_ = Refresh();

			return Line;
		}
	}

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
	/// Lets go of the anchor and the text and keeps the line and the column that the anchor had: the document is closed or the studio stopped, and the place is its line from now on.
	/// </summary>
	public void Detach()
	{
		_ = Refresh();

		_anchor = null;
		TextDocument = null;
	}
}
