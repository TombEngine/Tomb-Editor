using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using System.Collections.Generic;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Features.Outline;

/// <summary>
/// Arranges the symbols of a language into root groups for the Outline (plan T21), where the language has a form of its own (ClassicScript: Sections, Levels,
/// Includes, Defines). A language with no grouper shows its symbols as the provider gives them, as a tree.
/// </summary>
internal interface IOutlineGrouper
{
	/// <summary>
	/// Gets the language the grouper arranges.
	/// </summary>
	ScriptLanguageId LanguageId { get; }

	/// <summary>
	/// Groups the symbols of a document.
	/// </summary>
	/// <param name="symbols">The symbols the language provider gave.</param>
	/// <returns>The groups that have a symbol, in the order they show.</returns>
	IReadOnlyList<OutlineGroup> Group(IReadOnlyList<DocumentSymbol> symbols);
}

/// <summary>
/// A root group of the Outline.
/// </summary>
/// <param name="Key">The key of the group, also the last part of the key of its title in the string table (<c>Outline.Groups.&lt;Key&gt;</c>).</param>
/// <param name="Symbols">The symbols of the group.</param>
internal sealed record OutlineGroup(string Key, IReadOnlyList<DocumentSymbol> Symbols);
