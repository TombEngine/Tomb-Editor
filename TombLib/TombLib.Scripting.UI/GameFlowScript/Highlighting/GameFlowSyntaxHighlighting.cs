using Nickelony.CodeKit.Editor.Highlighting;
using Nickelony.CodeKit.Editor.Wpf.Highlighting;
using Nickelony.Toolkit.ColorSpaces;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.GameFlowScript.Resources;
using TombLib.Scripting.UI.Highlighting;
using TombLib.Scripting.UI.Resources;

namespace TombLib.Scripting.UI.GameFlowScript.Highlighting;

/// <summary>
/// Provides the highlighting definition for the GameFlow editor.
/// </summary>
public sealed class GameFlowSyntaxHighlighting : RegexHighlightingDefinition
{
	private readonly GameFlowColorScheme _scheme;

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowSyntaxHighlighting"/> class.
	/// </summary>
	/// <param name="scheme">The color scheme used for the highlighting rules.</param>
	public GameFlowSyntaxHighlighting(GameFlowColorScheme scheme)
		: base("GameFlowScript Rules")
	{
		_scheme = scheme;
	}

	/// <inheritdoc/>
	protected override IEnumerable<RegexHighlightingRule> BuildRules()
	{
		var rules = new List<RegexHighlightingRule>();

		rules.Add(new(new Regex(GameFlowPatterns.Comments), Style(_scheme.Comments)));
		rules.Add(new(new Regex(GameFlowPatterns.BlockComments), Style(_scheme.Comments)));

		if (GameFlowDefinitionCatalog.Sections.Count > 0)
			rules.Add(new(new Regex(GameFlowPatterns.Sections, RegexOptions.IgnoreCase), Style(_scheme.Sections)));

		if (GameFlowDefinitionCatalog.SpecialProperties.Count > 0)
			rules.Add(new(new Regex(GameFlowPatterns.SpecialProperties, RegexOptions.IgnoreCase), Style(_scheme.SpecialProperties)));

		if (GameFlowDefinitionCatalog.Properties.Count > 0)
			rules.Add(new(new Regex(GameFlowPatterns.Properties, RegexOptions.IgnoreCase), Style(_scheme.Properties)));

		if (GameFlowDefinitionCatalog.Constants.Count > 0)
			rules.Add(new(new Regex(GameFlowPatterns.Constants, RegexOptions.IgnoreCase), Style(_scheme.Constants)));

		rules.Add(new(new Regex(GameFlowPatterns.Values), Style(_scheme.Values)));

		return rules;
	}

	private static RegexHighlightingStyle Style(HighlightingObject scheme)
		=> new(ParseColor(scheme.HtmlColor), scheme.IsBold, scheme.IsItalic);

	// A scheme names its colors as #hex or as HTML color names (SteelBlue), which the shared parser reads; a color that does not parse leaves
	// the rule on the editor foreground.
	private static ArgbColor? ParseColor(string? htmlColor)
		=> ScriptingColorParser.TryParseColor(htmlColor, out var color) ? new ArgbColor(color.A, color.R, color.G, color.B) : null;
}
