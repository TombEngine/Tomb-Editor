using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using System.Collections.Generic;

namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// Arranges the document symbols of a ClassicScript file into the four root groups of the Outline pane: Sections, Levels, Includes
/// and Defines.
/// </summary>
public static class ClassicScriptOutlineGroups
{
	private static readonly ClassicScriptOutlineGroupKind[] s_order =
	[
		ClassicScriptOutlineGroupKind.Sections,
		ClassicScriptOutlineGroupKind.Levels,
		ClassicScriptOutlineGroupKind.Includes,
		ClassicScriptOutlineGroupKind.Defines
	];

	/// <summary>
	/// Groups the symbols by their kind, including the includes and defines that stand inside a section.
	/// </summary>
	/// <param name="symbols">The symbols of a file, as the ClassicScript symbol provider gives them.</param>
	/// <returns>The groups that have a symbol, in the order Sections, Levels, Includes, Defines.</returns>
	public static IReadOnlyList<ClassicScriptOutlineGroup> Group(IReadOnlyList<DocumentSymbol> symbols)
	{
		var byKind = new Dictionary<ClassicScriptOutlineGroupKind, List<DocumentSymbol>>();

		Collect(symbols, byKind);

		var groups = new List<ClassicScriptOutlineGroup>(s_order.Length);

		foreach (ClassicScriptOutlineGroupKind kind in s_order)
		{
			if (byKind.TryGetValue(kind, out List<DocumentSymbol>? list))
				groups.Add(new ClassicScriptOutlineGroup(kind, list));
		}

		return groups;
	}

	private static void Collect(IReadOnlyList<DocumentSymbol> symbols, Dictionary<ClassicScriptOutlineGroupKind, List<DocumentSymbol>> byKind)
	{
		foreach (DocumentSymbol symbol in symbols)
		{
			if (GetGroup(symbol.Kind) is { } group)
			{
				if (!byKind.TryGetValue(group, out List<DocumentSymbol>? list))
					byKind[group] = list = [];

				list.Add(new DocumentSymbol(symbol.Name, symbol.Kind, symbol.Range, symbol.SelectionRange) { Detail = symbol.Detail, Data = symbol.Data });
			}

			Collect(symbol.Children, byKind);
		}
	}

	private static ClassicScriptOutlineGroupKind? GetGroup(DocumentSymbolKind kind)
	{
		if (kind == DocumentSymbolKind.Section)
			return ClassicScriptOutlineGroupKind.Sections;

		if (kind == DocumentSymbolKind.Module)
			return ClassicScriptOutlineGroupKind.Levels;

		if (kind == DocumentSymbolKind.File)
			return ClassicScriptOutlineGroupKind.Includes;

		return kind == DocumentSymbolKind.Constant ? ClassicScriptOutlineGroupKind.Defines : null;
	}
}
