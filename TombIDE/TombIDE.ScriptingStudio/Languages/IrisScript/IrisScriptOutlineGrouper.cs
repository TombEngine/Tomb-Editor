using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Features.Outline;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Features;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Languages.IrisScript;

/// <summary>
/// The groups of the Outline for an IrisScript file, as WinForms listed them: Sections, Levels, Includes and Defines (empty groups are left out).
/// </summary>
internal sealed class IrisScriptOutlineGrouper : IOutlineGrouper
{
	/// <inheritdoc/>
	public ScriptLanguageId LanguageId => IrisScriptIds.Language;

	/// <inheritdoc/>
	public IReadOnlyList<OutlineGroup> Group(IReadOnlyList<DocumentSymbol> symbols)
		=> [.. IrisScriptOutlineGroups.Group(symbols).Select(static group => new OutlineGroup(group.Kind.ToString(), group.Symbols))];
}
