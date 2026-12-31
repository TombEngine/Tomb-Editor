using Nickelony.CodeKit.Text;

namespace TombLib.Scripting.TRX.Services;

/// <summary>
/// Provides document-level operations for TRX gameflow scripts.
/// All methods accept <see cref="ITextSnapshot"/> and return nullable
/// one-based line numbers instead of AvalonEdit types.
/// </summary>
public interface ITRXDocumentService
{
	/// <summary>
	/// Returns <see langword="true"/> when a level with the given
	/// <paramref name="levelName"/> is defined in <paramref name="source"/>.
	/// Compares the whole name with the text of each <c>title</c> property,
	/// wherever it is on its line, with its escaped quotes and backslashes
	/// taken as what they stand for. A title in a comment does not count.
	/// </summary>
	bool IsLevelScriptDefined(ITextSnapshot source, string levelName);

	/// <summary>
	/// Finds a level by <paramref name="levelName"/> using a
	/// <c>StartsWith</c> match against normalized title property values,
	/// and falls back to comment-name matching
	/// (<c>// Level N: Name</c> patterns). Returns the one-based line
	/// number, or <see langword="null"/> when no matching line is found.
	/// </summary>
	int? FindDocumentLineOfLevel(ITextSnapshot source, string levelName);
}
