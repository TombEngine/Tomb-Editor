using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using System.Collections.Generic;

namespace TombLib.Scripting.IrisScript.Features;

/// <summary>
/// A root group of the outline of an IrisScript file with its symbols.
/// </summary>
public sealed class IrisScriptOutlineGroup
{
	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptOutlineGroup"/> class.
	/// </summary>
	/// <param name="kind">The group.</param>
	/// <param name="symbols">The symbols of the group, in document order and without children.</param>
	public IrisScriptOutlineGroup(IrisScriptOutlineGroupKind kind, IReadOnlyList<DocumentSymbol> symbols)
	{
		Kind = kind;
		Symbols = symbols;
	}

	/// <summary>
	/// Gets the group.
	/// </summary>
	public IrisScriptOutlineGroupKind Kind { get; }

	/// <summary>
	/// Gets the localization key of the name of the group (<c>Outline.Sections</c>, <c>Outline.Levels</c>, ...).
	/// </summary>
	public string NameKey => "Outline." + Kind;

	/// <summary>
	/// Gets the symbols of the group, in document order and without children.
	/// </summary>
	public IReadOnlyList<DocumentSymbol> Symbols { get; }
}
