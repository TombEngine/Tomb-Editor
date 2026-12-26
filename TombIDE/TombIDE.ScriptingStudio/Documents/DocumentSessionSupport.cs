using System;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What the language of the active document can ever do, which the menus use to hide a command (<c>WithSupport</c>).
/// </summary>
internal static class DocumentSessionSupport
{
	/// <summary>
	/// Tells whether the language of the active document has a feature. With no script editor open (none, or a string table) nothing is unsupported, so the commands are dimmed
	/// with their reason and not hidden.
	/// </summary>
	/// <param name="documents">The documents whose active view is asked.</param>
	/// <param name="has">Tells whether a set of language features has the feature.</param>
	/// <returns><see langword="true"/> when there is no active script editor or its language has the feature.</returns>
	public static bool Supports(this DocumentSession documents, Func<LanguageFeatures, bool> has)
		=> documents.ActiveView is not { } view || (view.Features is { } features && has(features));
}
