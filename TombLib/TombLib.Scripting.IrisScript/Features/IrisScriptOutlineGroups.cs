using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using System.Collections.Generic;

namespace TombLib.Scripting.IrisScript.Features;

/// <summary>
/// Arranges the document symbols of an IrisScript file into the four root groups of the Outline pane: Sections, Levels, Includes
/// and Defines.
/// </summary>
public static class IrisScriptOutlineGroups
{
	private static readonly IrisScriptOutlineGroupKind[] s_order =
	[
		IrisScriptOutlineGroupKind.Sections,
		IrisScriptOutlineGroupKind.Levels,
		IrisScriptOutlineGroupKind.Includes,
		IrisScriptOutlineGroupKind.Defines
	];

	/// <summary>
	/// Groups the symbols by their kind, including the includes and defines that stand inside a section.
	/// </summary>
	/// <param name="symbols">The symbols of a file, as the IrisScript symbol provider gives them.</param>
	/// <returns>The groups that have a symbol, in the order Sections, Levels, Includes, Defines.</returns>
	public static IReadOnlyList<IrisScriptOutlineGroup> Group(IReadOnlyList<DocumentSymbol> symbols)
	{
		var byKind = new Dictionary<IrisScriptOutlineGroupKind, List<DocumentSymbol>>();

		Collect(symbols, byKind);

		var groups = new List<IrisScriptOutlineGroup>(s_order.Length);

		foreach (IrisScriptOutlineGroupKind kind in s_order)
		{
			if (byKind.TryGetValue(kind, out List<DocumentSymbol>? list))
				groups.Add(new IrisScriptOutlineGroup(kind, list));
		}

		return groups;
	}

	private static void Collect(IReadOnlyList<DocumentSymbol> symbols, Dictionary<IrisScriptOutlineGroupKind, List<DocumentSymbol>> byKind)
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

	private static IrisScriptOutlineGroupKind? GetGroup(DocumentSymbolKind kind)
	{
		if (kind == DocumentSymbolKind.Section)
			return IrisScriptOutlineGroupKind.Sections;

		if (kind == DocumentSymbolKind.Module)
			return IrisScriptOutlineGroupKind.Levels;

		if (kind == DocumentSymbolKind.File)
			return IrisScriptOutlineGroupKind.Includes;

		return kind == DocumentSymbolKind.Constant ? IrisScriptOutlineGroupKind.Defines : null;
	}
}
