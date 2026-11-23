using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Features.Outline;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Features;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript;

/// <summary>
/// The groups of the Outline for a ClassicScript file, as WinForms listed them: Sections, Levels, Includes and Defines (empty groups are left out).
/// </summary>
internal sealed class ClassicScriptOutlineGrouper : IOutlineGrouper
{
	/// <inheritdoc/>
	public ScriptLanguageId LanguageId => ClassicScriptIds.Language;

	/// <inheritdoc/>
	public IReadOnlyList<OutlineGroup> Group(IReadOnlyList<DocumentSymbol> symbols)
		=> [.. ClassicScriptOutlineGroups.Group(symbols).Select(static group => new OutlineGroup(group.Kind.ToString(), group.Symbols))];
}
