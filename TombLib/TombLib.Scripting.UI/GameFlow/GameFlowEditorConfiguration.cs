using System.IO;
using TombLib.Scripting.GameFlowScript.Resources;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.GameFlowScript.Highlighting;
using TombLib.Scripting.UI.Resources;
using TombLib.Utils;

namespace TombLib.Scripting.UI.GameFlowScript;

/// <summary>
/// Configuration for the GameFlow editor, including its color scheme.
/// </summary>
public sealed class GameFlowEditorConfiguration : ColorSchemeConfigBase<GameFlowColorScheme>
{
	/// <inheritdoc/>
	public override string DefaultPath { get; }

	// Color scheme

	/// <inheritdoc/>
	protected override string GetColorSchemeFilePath(string colorSchemeName)
		=> Path.Combine(ScriptingPaths.Default.GameFlowColorConfigsDirectory, colorSchemeName + ScriptingDefaults.ColorSchemeFileExtension);

	/// <inheritdoc/>
	protected override GameFlowColorScheme ReadColorSchemeFile(string colorSchemeFilePath)
		=> JsonUtils.ReadJsonFile<GameFlowColorScheme>(colorSchemeFilePath);

	// Construction

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowEditorConfiguration"/> class.
	/// </summary>
	public GameFlowEditorConfiguration()
	{
		DefaultPath = Path.Combine(ScriptingPaths.Default.TextEditorConfigsDirectory, GameFlowConfigurationDefaults.ConfigurationFileName);

		AutoCloseParentheses = false;
		AutoCloseBraces = false;
		AutoCloseBrackets = false;
		AutoCloseDoubleQuotes = false;
		AutoCloseSingleQuotes = false;

		SelectedColorSchemeName = ScriptingDefaults.SelectedColorSchemeName;
	}
}
