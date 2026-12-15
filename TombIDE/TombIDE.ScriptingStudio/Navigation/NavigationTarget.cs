using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;

namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// Where a jump goes (plan 2.5): a file, optionally a range in it and optionally the identity of the symbol the range belongs to. Outline,
/// search results, problems, references, output links and the Script Catalog all produce one and hand it to <see cref="INavigationService"/>.
/// </summary>
/// <remarks>
/// A range is in the position form of the language libraries (zero-based line and UTF-16 column), so a result that knows a line and a column needs
/// no text to build its target; the service turns it into an offset once the document is open and clamps it to the text. A target with no
/// range shows the start of the file. The symbol is carried for the history and for navigation by name; the service uses the range when there is
/// one.
/// </remarks>
/// <param name="Document">The file or document to show.</param>
/// <param name="Range">The range to select, or <see langword="null"/> to show the start of the document.</param>
/// <param name="Symbol">The symbol the range belongs to, or <see langword="null"/> when the source does not know one.</param>
public sealed record NavigationTarget(DocumentUri Document, TextPositionRange? Range = null, NavigationSymbol? Symbol = null)
{
	/// <summary>
	/// Makes a target for a file path.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <param name="range">The range to select, or <see langword="null"/>.</param>
	/// <param name="symbol">The symbol, or <see langword="null"/>.</param>
	/// <returns>The target.</returns>
	public static NavigationTarget ForFile(string path, TextPositionRange? range = null, NavigationSymbol? symbol = null)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(path);

		return new NavigationTarget(DocumentUri.FromLocalPath(System.IO.Path.GetFullPath(path)), range, symbol);
	}

	/// <summary>
	/// Makes a target for a line of a file, as a result list gives it.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <param name="line">The line, zero-based.</param>
	/// <param name="character">The column, zero-based.</param>
	/// <param name="length">How many characters to select; zero puts only the caret there.</param>
	/// <returns>The target.</returns>
	public static NavigationTarget ForPosition(string path, int line, int character = 0, int length = 0)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(line);
		ArgumentOutOfRangeException.ThrowIfNegative(character);
		ArgumentOutOfRangeException.ThrowIfNegative(length);

		return ForFile(path, new TextPositionRange(new TextPosition(line, character), new TextPosition(line, character + length)));
	}
}
