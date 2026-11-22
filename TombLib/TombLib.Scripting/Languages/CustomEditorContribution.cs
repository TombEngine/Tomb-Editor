using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.FileEnumeration;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Offers a custom editor for some of the files of a language, next to the text editor.
/// </summary>
/// <remarks>
/// Every file opens in the text editor unless the user or a default picks a custom editor. A contribution names the
/// file patterns, an optional content check, and whether it is the default editor for the files it matches. The editor
/// itself lives in the application layer, which registers a factory under <see cref="EditorId"/>, because this layer
/// has no user interface types. Unmatched files open as plain text; there is no document kind enumeration.
/// </remarks>
/// <param name="EditorId">The identifier of the editor, under which the application registers its factory.</param>
/// <param name="DisplayNameKey">The localization key of the editor name shown in the "Open With" list.</param>
/// <param name="FilePatterns">Globs of the file names the editor can open, for example <c>*.txt</c>.</param>
/// <param name="ContentCheck">A check on the text of a matching file, or <see langword="null"/> when the patterns decide alone.</param>
/// <param name="IsDefault">Whether the editor opens the files it matches by default.</param>
public sealed record CustomEditorContribution(
	string EditorId,
	string DisplayNameKey,
	IReadOnlyList<string> FilePatterns,
	Func<ITextSnapshot, bool>? ContentCheck,
	bool IsDefault)
{
	/// <summary>
	/// Gets a value indicating whether <see cref="Matches"/> needs the text of the file.
	/// </summary>
	public bool RequiresContent => ContentCheck is not null;

	/// <summary>
	/// Determines whether the editor can open a file.
	/// </summary>
	/// <param name="fileName">The name of the file, without its folder.</param>
	/// <param name="content">The text of the file; it is only read when <see cref="RequiresContent"/> is <see langword="true"/>.</param>
	/// <param name="comparison">The path comparison policy; defaults to the policy of the current platform.</param>
	/// <returns>
	/// <see langword="true"/> when a file pattern matches the name and the content check, when there is one, accepts the text.
	/// </returns>
	public bool Matches(string fileName, ITextSnapshot? content = null, LocalPathComparisonPolicy? comparison = null)
	{
		var filter = new PathGlobFilter(FilePatterns, comparison ?? LocalPathComparisonPolicy.ForCurrentPlatform);

		if (!filter.Matches(fileName))
			return false;

		return ContentCheck is null || (content is not null && ContentCheck(content));
	}
}
