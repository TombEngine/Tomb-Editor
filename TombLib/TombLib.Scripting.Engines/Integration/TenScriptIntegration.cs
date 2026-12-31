using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua.Documents;

namespace TombLib.Scripting.Engines.Integration;

/// <summary>
/// The script integration of Tomb Engine, which scripts in Lua: it registers, renames, removes and checks levels in <c>Gameflow.lua</c> and <c>Strings.lua</c>, and creates the
/// Lua file of a new level.
/// </summary>
/// <remarks>
/// <para>
/// Registration is the text in the format that earlier TombIDE releases wrote (existing scripts depend on it): the level definition appended to
/// <c>Gameflow.lua</c>, the language entry inserted into the strings table of <c>Strings.lua</c> (the table that <c>TEN.Flow.SetStrings</c> names),
/// and <c>Levels\&lt;name&gt;.lua</c> with the level function stubs, created in the same edit when it does not exist and its name is a file name
/// below the script folder (a data file name with a path in it creates no file: generated files stay inside the script root). The three changes are
/// one <see cref="WorkspaceEdit"/>, so they are one undo step. Rename changes <c>Strings.lua</c> only: the name of the level that is added, else the first string with the name. Removal takes the
/// statements of the level and its language entry out; the Lua file of the level stays, because the user has written it by then. The status asks the Lua
/// library whether the level has its language entry and its <c>TEN.Flow.AddLevel</c> registration, and whether the name is a string of the strings
/// file.
/// </para>
/// </remarks>
public sealed class TenScriptIntegration : IEngineScriptIntegration
{
	private readonly ScriptWorkspace _workspace;
	private readonly IDocumentSnapshotSource _snapshots;
	private readonly ILogger _logger;
	private readonly TombEngineLanguageScriptService _languageService = new();
	private readonly TombEngineLevelScriptService _levelService = new();
	private readonly TombEngineLevelRemovalService _removalService = new();

	/// <summary>
	/// Initializes a new instance of the <see cref="TenScriptIntegration"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	/// <param name="logger">The logger of the warnings, or <see langword="null"/> to log nothing.</param>
	public TenScriptIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots, ILogger? logger = null)
	{
		_workspace = workspace;
		_snapshots = snapshots;
		_logger = logger ?? NullLogger.Instance;
	}

	private string ScriptFile => _workspace.MainScriptFile ?? Path.Combine(_workspace.ScriptFolder, "Gameflow.lua");

	private string LanguageFile => _workspace.DefaultLanguageFile ?? Path.Combine(_workspace.ScriptFolder, "Strings.lua");

	/// <inheritdoc/>
	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
	{
		ITextSnapshot? script = await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false);
		ITextSnapshot? language = await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false);

		return new LevelScriptStatus(
			script is not null && language is not null && _levelService.IsLevelScriptDefined(script, language, levelName),
			language is not null && language.GetText(0, language.TextLength).Contains(Quote(levelName), StringComparison.Ordinal));
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken)
	{
		var changes = new List<WorkspaceChange>();

		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is { } script)
		{
			TextEdit append = SnapshotEdits.Insert(script, script.TextLength, Environment.NewLine + CreateGameFlowScript(level) + Environment.NewLine);

			changes.Add(new TextDocumentEdit(DocumentUri.FromLocalPath(ScriptFile), [append]));
		}

		if (await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false) is { } language)
		{
			if (_languageService.InsertLanguageScript(DocumentUri.FromLocalPath(LanguageFile), language, CreateLanguageScript(level)) is { } insertion)
				changes.AddRange(insertion.Edit.Changes);
			else
				_logger.LogWarning("The name of the level {Level} was not added to {File}: it has no strings table that TEN.Flow.SetStrings names.", level.LevelName, LanguageFile);
		}

		await AddLevelFileAsync(level, changes, cancellationToken).ConfigureAwait(false);

		return new WorkspaceEdit(changes);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken)
	{
		if (await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false) is not { } language)
			return new WorkspaceEdit([]);

		// An item can have the same name, so the entry of the level is looked for first; without one it is the first string with the name.
		ITextSnapshot? script = await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false);
		int? levelLine = script is null ? null : _levelService.FindLevelLine(script, language, oldName);
		string oldQuoted = Quote(oldName);
		int lineNumber = 0;

		TextEdit? edit = SnapshotEdits.ReplaceFirstMatchingLine(language, lineText =>
		{
			if (++lineNumber != (levelLine ?? lineNumber))
				return null;

			int index = lineText.IndexOf(oldQuoted, StringComparison.Ordinal);

			return index < 0 ? null : lineText[..index] + Quote(newName) + lineText[(index + oldQuoted.Length)..];
		});

		return SnapshotEdits.ToWorkspaceEdit(DocumentUri.FromLocalPath(LanguageFile), edit) ?? new WorkspaceEdit([]);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RemoveLevelAsync(string levelName, CancellationToken cancellationToken)
	{
		if (await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false) is not { } language)
			return new WorkspaceEdit([]);

		ITextSnapshot? script = await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false);
		LevelRemoval removal = _removalService.CreateRemoval(script, language, levelName);

		if (removal.Failure is { } failure)
			_logger.LogDebug("The level {Level} cannot be removed from the scripts: {Reason}", levelName, failure);

		var changes = new List<WorkspaceChange>();

		if (removal.ScriptEdits.Count > 0)
			changes.Add(new TextDocumentEdit(DocumentUri.FromLocalPath(ScriptFile), removal.ScriptEdits));

		if (removal.LanguageEdits.Count > 0)
			changes.Add(new TextDocumentEdit(DocumentUri.FromLocalPath(LanguageFile), removal.LanguageEdits));

		return new WorkspaceEdit(changes);
	}

	/// <summary>
	/// Creates the level definition that is appended to <c>Gameflow.lua</c>, in the format that earlier TombIDE releases wrote.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The text, without a line break at its end.</returns>
	public static string CreateGameFlowScript(LevelRegistration level)
	{
		string name = level.DataFileName;
		string horizon = level.Horizon ? "true" : "false";

		return string.Join(
			"\r\n",
			$"-- {name} level",
			string.Empty,
			$"{name} = TEN.Flow.Level()",
			string.Empty,
			$"{name}.nameKey = \"{name}\"",
			$"{name}.scriptFile = \"Scripts\\\\Levels\\\\{name}.lua\"",
			$"{name}.ambientTrack = \"{level.AmbientSoundId}\"",
			$"{name}.horizon1.enabled = {horizon}",
			$"{name}.levelFile = \"Data\\\\{name}.ten\"",
			$"{name}.loadScreenFile = \"Screens\\\\loading.png\"",
			string.Empty,
			$"TEN.Flow.AddLevel({name})");
	}

	/// <summary>
	/// Creates the language entry that is inserted into <c>Strings.lua</c>, in the format that earlier TombIDE releases wrote.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The text.</returns>
	public static string CreateLanguageScript(LevelRegistration level)
		=> $"\t{level.DataFileName} = {{ {Quote(level.LevelName)} }}";

	/// <summary>
	/// Creates the text of the Lua file of a level, in the format that earlier TombIDE releases wrote.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The text, which ends with one line break.</returns>
	public static string CreateLevelFile(LevelRegistration level)
	{
		return string.Join(
			"\r\n",
			$"-- FILE: Levels\\{level.DataFileName}.lua",
			string.Empty,
			"LevelFuncs.OnLoad = function() end",
			"LevelFuncs.OnSave = function() end",
			"LevelFuncs.OnStart = function() end",
			"LevelFuncs.OnLoop = function() end",
			"LevelFuncs.OnEnd = function() end",
			"LevelFuncs.OnUseItem = function() end",
			"LevelFuncs.OnFreeze = function() end",
			string.Empty);
	}

	// The file of the level goes below the script folder only, and never over a file that exists.
	private async Task AddLevelFileAsync(LevelRegistration level, List<WorkspaceChange> changes, CancellationToken cancellationToken)
	{
		string fileName = level.DataFileName + ".lua";

		if (string.IsNullOrWhiteSpace(level.DataFileName) || !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
		{
			_logger.LogWarning("The Lua file of the level {Level} was not created: {Name} is no file name.", level.LevelName, level.DataFileName);

			return;
		}

		string path = Path.Combine(_workspace.ScriptFolder, "Levels", fileName);

		if (await _snapshots.GetSnapshotAsync(path, cancellationToken).ConfigureAwait(false) is not null)
		{
			_logger.LogWarning("The Lua file {File} of the level {Level} exists already, so it was left as it is.", path, level.LevelName);

			return;
		}

		DocumentUri uri = DocumentUri.FromLocalPath(path);

		changes.Add(new CreateFile(uri));
		changes.Add(new TextDocumentEdit(uri, [new TextEdit(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0)), CreateLevelFile(level))]));
	}

	// A Lua string literal: the backslash and the quote are escaped, so a level name with a quote is still one string.
	private static string Quote(string value)
		=> "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
}
