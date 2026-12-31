using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Editing;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.GameFlowScript.Writers;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Engines.Integration;

/// <summary>
/// The script integration of the TR2 and TR3 engines, which script in GameFlow: it registers, renames, removes and checks levels in <c>Script.txt</c>.
/// </summary>
/// <remarks>
/// <para>
/// Registration appends the <c>LEVEL:</c> block in the format that earlier TombIDE releases wrote (existing scripts depend on it), unchanged except
/// for the picture of the engine (TR2 <c>pix\mansion.pcx</c>, TR3 <c>pix\house.bmp</c>, which is the one thing that differs); it does not touch the
/// language file. Rename changes the <c>LEVEL:</c> line only, and removal takes the block out. The status follows the script entry for both flags, because the engine has no language
/// string of a level to check. A game that has no main script file in its workspace is a request with nothing to edit.
/// </para>
/// </remarks>
public sealed class GameFlowScriptIntegration : IEngineScriptIntegration
{
	private readonly ScriptWorkspace _workspace;
	private readonly IDocumentSnapshotSource _snapshots;
	private readonly string _picture;
	private readonly GameFlowScriptWriter _writer = new();
	private readonly GameFlowScriptDocumentService _documents = new(new GameFlowScriptLineService());

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowScriptIntegration"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	/// <param name="picture">The loading picture of the level block: the one that earlier TombIDE releases wrote for the engine.</param>
	public GameFlowScriptIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots, string picture)
	{
		_workspace = workspace;
		_snapshots = snapshots;
		_picture = picture;
	}

	private string ScriptFile => _workspace.MainScriptFile ?? Path.Combine(_workspace.ScriptFolder, "Script.txt");

	/// <inheritdoc/>
	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
	{
		ITextSnapshot? script = await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false);
		bool defined = script is not null && _documents.IsLevelScriptDefined(script, levelName);

		return new LevelScriptStatus(defined, defined);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken)
	{
		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is not { } script)
			return new WorkspaceEdit([]);

		TextEdit edit = SnapshotEdits.Insert(script, script.TextLength, Environment.NewLine + CreateLevelBlock(level, _picture) + Environment.NewLine);

		return new WorkspaceEdit([new TextDocumentEdit(DocumentUri.FromLocalPath(ScriptFile), [edit])]);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken)
	{
		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is not { } script)
			return new WorkspaceEdit([]);

		return _writer.RenameLevelScript(DocumentUri.FromLocalPath(ScriptFile), script, oldName, newName) ?? new WorkspaceEdit([]);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RemoveLevelAsync(string levelName, CancellationToken cancellationToken)
	{
		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is not { } script)
			return new WorkspaceEdit([]);

		return _writer.RemoveLevelBlock(DocumentUri.FromLocalPath(ScriptFile), script, levelName) ?? new WorkspaceEdit([]);
	}

	/// <summary>
	/// Creates the text of the <c>LEVEL:</c> block of a level, in the format that earlier TombIDE releases wrote.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <param name="picture">The loading picture, for example <c>pix\mansion.pcx</c>.</param>
	/// <returns>The block, without a line break at its end.</returns>
	public static string CreateLevelBlock(LevelRegistration level, string picture)
	{
		return string.Join(
			"\r\n",
			$"LEVEL: {level.LevelName}",
			string.Empty,
			$"\tLOAD_PIC: {picture}",
			$"\tTRACK: {level.AmbientSoundId}",
			$"\tGAME: data\\{level.DataFileName.ToLowerInvariant()}.tr2",
			"\tCOMPLETE:",
			string.Empty,
			"END:");
	}
}
