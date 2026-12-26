using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.FileEnumeration;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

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
	// The glob filters are built once per contribution (the editor list is asked for every opened file). They live beside
	// the record, not in it, so the record stays a plain value for equality and with expressions.
	private static readonly ConditionalWeakTable<CustomEditorContribution, FileFilters> s_filters = new();

	/// <summary>
	/// Gets a value indicating whether <see cref="Matches"/> needs the text of the file.
	/// </summary>
	public bool RequiresContent => ContentCheck is not null;

	/// <summary>
	/// Determines whether the editor can open a file.
	/// </summary>
	/// <param name="fileName">The name of the file, without its folder.</param>
	/// <param name="content">The text of the file; it is only read when <see cref="RequiresContent"/> is <see langword="true"/>.</param>
	/// <param name="pathComparison">The path comparison policy; defaults to the policy of the current platform.</param>
	/// <returns>
	/// <see langword="true"/> when a file pattern matches the name and the content check, when there is one, accepts the text.
	/// </returns>
	public bool Matches(string fileName, ITextSnapshot? content = null, LocalPathComparisonPolicy? pathComparison = null)
	{
		if (!MatchesFileName(fileName, pathComparison))
			return false;

		return ContentCheck is null || (content is not null && ContentCheck(content));
	}

	/// <summary>
	/// Determines whether a file name matches a pattern of the editor, without the content check: a caller that has to read the file first asks this, so
	/// it reads only a file that can match.
	/// </summary>
	/// <param name="fileName">The name of the file, without its folder.</param>
	/// <param name="pathComparison">The path comparison policy; defaults to the policy of the current platform.</param>
	/// <returns><see langword="true"/> when a file pattern matches the name.</returns>
	public bool MatchesFileName(string fileName, LocalPathComparisonPolicy? pathComparison = null)
	{
		LocalPathComparisonPolicy policy = pathComparison ?? LocalPathComparisonPolicy.ForCurrentPlatform;

		return s_filters.GetValue(this, static contribution => new FileFilters(contribution.FilePatterns)).Get(policy).Matches(fileName);
	}

	private sealed class FileFilters(IReadOnlyList<string> patterns)
	{
		private PathGlobFilter? _caseSensitive;
		private PathGlobFilter? _caseInsensitive;

		public PathGlobFilter Get(LocalPathComparisonPolicy policy)
			=> policy.IgnoreCase
				? _caseInsensitive ??= new(patterns, policy)
				: _caseSensitive ??= new(patterns, policy);
	}
}
