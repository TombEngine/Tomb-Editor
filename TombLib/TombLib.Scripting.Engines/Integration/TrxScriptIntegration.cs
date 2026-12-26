using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.TRX;
using TombLib.Scripting.TRX.Services;
using TombLib.Scripting.TRX.Writers;

namespace TombLib.Scripting.Engines.Integration;

/// <summary>
/// The script integration of the TRX engines (TR1X, TR2X, TR3X): it registers, renames, removes and checks levels in <c>gameflow.json5</c>.
/// </summary>
/// <remarks>
/// <para>
/// Registration is one positional insert into the <c>levels</c> array (<see cref="TrxScriptWriter.RegisterLevelScript"/>): the file is never reserialized, every other
/// byte stays. When the array or its last level cannot be found unambiguously the request fails with an <see cref="InvalidOperationException"/> that names the
/// reason (a missing file too), a warning is logged, and nothing changes, so the caller can tell the user that the level was not added to the script. Rename keeps the title-only
/// edit, and it changes the title in <c>strings.json5</c> too. Removal takes out one entry of the array, and the entry at the same position of <c>strings.json5</c>, only when both are unambiguous. A TRX project has no language file, so the string flag of the status follows the script flag.
/// </para>
/// </remarks>
public sealed class TrxScriptIntegration : IEngineScriptIntegration
{
	private readonly ScriptWorkspace _workspace;
	private readonly IDocumentSnapshotSource _snapshots;
	private readonly ILogger _logger;
	private readonly TrxScriptWriter _writer = new();
	private readonly TRXDocumentService _documents = new(new TRXLineService());

	/// <summary>
	/// Initializes a new instance of the <see cref="TrxScriptIntegration"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	/// <param name="logger">The logger of the warnings, or <see langword="null"/> to log nothing.</param>
	public TrxScriptIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots, ILogger? logger = null)
	{
		_workspace = workspace;
		_snapshots = snapshots;
		_logger = logger ?? NullLogger.Instance;
	}

	private string ScriptFile => _workspace.MainScriptFile ?? Path.Combine(_workspace.ScriptFolder, "gameflow.json5");

	// The titles of the levels of TRX 1.x sit beside the game flow.
	private string StringsFile => Path.Combine(Path.GetDirectoryName(ScriptFile) ?? _workspace.ScriptFolder, "strings.json5");

	/// <inheritdoc/>
	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
	{
		ITextSnapshot? script = await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false);
		bool defined = script is not null && IsDefined(script, levelName);

		if (script is not null && !defined && await _snapshots.GetSnapshotAsync(StringsFile, cancellationToken).ConfigureAwait(false) is { } strings)
			defined = _documents.IsLevelScriptDefined(strings, levelName);

		return new LevelScriptStatus(defined, defined);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken)
	{
		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is not { } script)
		{
			_logger.LogWarning("The level {Level} was not added: {File} was not found.", level.LevelName, ScriptFile);

			// A missing game flow file is a failure the user must hear about, as an ambiguous one is, not a silent success.
			throw new InvalidOperationException($"The level '{level.LevelName}' was not added to the script: {Path.GetFileName(ScriptFile)} was not found.");
		}

		TrxRegistrationResult result = _writer.RegisterLevelScript(DocumentUri.FromLocalPath(ScriptFile), script, level);

		if (result.Edit is not { } edit)
			throw Refuse(level, ScriptFile, result.Failure);

		// TRX 1.x keeps the title of a level in strings.json5, matched to the game flow by position: both files change in one edit, so one undo step takes both back.
		// An engine folder without that file keeps its titles in the game flow (older engines), and nothing else is to change.
		if (await _snapshots.GetSnapshotAsync(StringsFile, cancellationToken).ConfigureAwait(false) is not { } strings)
			return edit;

		TrxRegistrationResult title = _writer.RegisterLevelTitle(DocumentUri.FromLocalPath(StringsFile), strings, level.LevelName, result.LevelCount);

		if (title.Edit is not { } titleEdit)
			throw Refuse(level, StringsFile, title.Failure);

		return new WorkspaceEdit([.. edit.Changes, .. titleEdit.Changes]);
	}

	private InvalidOperationException Refuse(LevelRegistration level, string file, string? reason)
	{
		_logger.LogWarning("The level {Level} was not added to {File}: {Reason}", level.LevelName, file, reason);

		return new InvalidOperationException($"The level '{level.LevelName}' was not added to the script: {reason}");
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken)
	{
		var changes = new System.Collections.Generic.List<WorkspaceChange>();

		// The title is in the game flow of an older engine and in strings.json5 of TRX 1.x; whichever holds it changes.
		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is { } script
			&& _writer.RenameLevelScript(DocumentUri.FromLocalPath(ScriptFile), script, oldName, newName) is { } scriptEdit)
		{
			changes.AddRange(scriptEdit.Changes);
		}

		if (await _snapshots.GetSnapshotAsync(StringsFile, cancellationToken).ConfigureAwait(false) is { } strings
			&& _writer.RenameLevelScript(DocumentUri.FromLocalPath(StringsFile), strings, oldName, newName) is { } stringsEdit)
		{
			changes.AddRange(stringsEdit.Changes);
		}

		return new WorkspaceEdit(changes);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RemoveLevelAsync(string levelName, CancellationToken cancellationToken)
	{
		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is not { } script)
			return new WorkspaceEdit([]);

		ITextSnapshot? strings = await _snapshots.GetSnapshotAsync(StringsFile, cancellationToken).ConfigureAwait(false);
		TrxRegistrationResult result = _writer.RemoveLevel(DocumentUri.FromLocalPath(ScriptFile), script, DocumentUri.FromLocalPath(StringsFile), strings, levelName);

		if (result.Edit is null)
			_logger.LogWarning("The level {Level} was not removed from {File}: {Reason}", levelName, ScriptFile, result.Failure);

		return result.Edit ?? new WorkspaceEdit([]);
	}

	// A level is named by its title property or, as the template of the engine does, by the comment above it.
	private bool IsDefined(ITextSnapshot script, string levelName)
	{
		if (_documents.IsLevelScriptDefined(script, levelName))
			return true;

		foreach (ITextLine line in script.Lines)
		{
			if (TRXLevelNameParser.ReadLevelComment(script.GetText(line.Offset, line.Length)) == levelName)
				return true;
		}

		return false;
	}
}
