namespace TombIDE.Fixtures;

/// <summary>
/// What a level rename offers for an engine: the label of the script option, and the state of that option for each combination of what the scripts already
/// contain about the level. The state keys are <c>both</c>, <c>languageOnly</c>, <c>scriptOnly</c> and <c>neither</c>.
/// </summary>
public sealed record LevelRenameRule(string ScriptRenameText, Dictionary<string, RenameOptionState> States);

/// <summary>
/// The state of the script option of a level rename.
/// </summary>
public sealed record RenameOptionState(bool CanRenameScript, bool ShowScriptError, bool ShowLanguageError);
