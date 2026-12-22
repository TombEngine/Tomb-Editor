using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.ReferenceData;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Syntaxes;
using TombLib.Scripting.IrisScript.Writers;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Engines.Integration;

/// <summary>
/// The script integration of the engines that use IrisScript (TR4 and, through <see cref="TrngScriptIntegration"/>, TRNG): it registers, renames, removes and checks
/// levels in <c>Script.txt</c> and the default language file.
/// </summary>
/// <remarks>
/// <para>
/// It reads the files through the document snapshot source, so an open document answers with its unsaved text and a closed one is read from disk, and it
/// returns <see cref="WorkspaceEdit"/>s that the host applies as one undo step. A file the engine does not have (no main script file, no language file) is left
/// out of the edit instead of failing the request. The text of a level block is the format that earlier TombIDE releases wrote, unchanged (existing scripts depend on it).
/// </para>
/// </remarks>
public class IrisScriptIntegration : IEngineScriptIntegration
{
	private readonly ScriptWorkspace _workspace;
	private readonly IDocumentSnapshotSource _snapshots;
	private readonly IIrisScriptCommandService _commands;
	private readonly IrisScriptScriptWriter _scriptWriter;
	private readonly IrisScriptLanguageFileWriter _languageWriter;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptIntegration"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	public IrisScriptIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots)
		: this(workspace, snapshots, IrisScriptDialect.Tr4)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptIntegration"/> class for a dialect.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	/// <param name="dialect">The dialect, which decides the mnemonic constants the writers know: plain TR4 script has the constants of its own language service, not the TRNG ones.</param>
	protected IrisScriptIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots, IrisScriptDialect dialect)
	{
		_workspace = workspace;
		_snapshots = snapshots;

		var lineService = new IrisScriptLineService();
		var mnemonics = new IrisScriptMnemonicCatalogService(IrisScriptReferenceSource.Default, dialect);

		_commands = new IrisScriptCommandService(lineService, mnemonics, new IrisScriptSyntaxCatalogService());

		_scriptWriter = new IrisScriptScriptWriter(_commands, new IrisScriptIndexService(_commands, lineService, mnemonics), lineService);
		_languageWriter = new IrisScriptLanguageFileWriter(_commands, lineService);
	}

	/// <summary>
	/// Gets the full path of the main script file.
	/// </summary>
	protected string ScriptFile => _workspace.MainScriptFile ?? Path.Combine(_workspace.ScriptFolder, "Script.txt");

	/// <summary>
	/// Gets the full path of the language file of the default game language.
	/// </summary>
	protected string LanguageFile => _workspace.DefaultLanguageFile ?? Path.Combine(_workspace.ScriptFolder, "English.txt");

	/// <summary>
	/// Gets the writer of the script file.
	/// </summary>
	protected IrisScriptScriptWriter ScriptWriter => _scriptWriter;

	/// <summary>
	/// Gets the writer of the language file.
	/// </summary>
	protected IrisScriptLanguageFileWriter LanguageWriter => _languageWriter;

	/// <inheritdoc/>
	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
	{
		ITextSnapshot? script = await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false);
		ITextSnapshot? language = await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false);

		return new LevelScriptStatus(
			script is not null && _commands.IsLevelScriptDefined(script, levelName),
			language is not null && _commands.IsLevelLanguageStringDefined(language, levelName));
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken)
	{
		var edits = new List<WorkspaceEdit?>();

		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is { } script)
			edits.Add(_scriptWriter.AppendLevelBlock(DocumentUri.FromLocalPath(ScriptFile), script, CreateLevelBlock(level)));

		if (await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false) is { } language)
			edits.Add(_languageWriter.AddLevelName(DocumentUri.FromLocalPath(LanguageFile), language, level.LevelName));

		return Merge(edits);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken)
	{
		var edits = new List<WorkspaceEdit?>();

		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is { } script)
			edits.Add(_scriptWriter.RenameLevelScript(DocumentUri.FromLocalPath(ScriptFile), script, oldName, newName));

		if (await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false) is { } language)
			edits.Add(_languageWriter.RenameLanguageString(DocumentUri.FromLocalPath(LanguageFile), language, oldName, newName));

		return Merge(edits);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RemoveLevelAsync(string levelName, CancellationToken cancellationToken)
	{
		var edits = new List<WorkspaceEdit?>();
		bool isShared = false;

		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is { } script)
		{
			WorkspaceEdit? block = _scriptWriter.RemoveLevelBlock(DocumentUri.FromLocalPath(ScriptFile), script, levelName);

			edits.Add(block);

			// The string goes with the last command that names it: another level with the same name still shows it.
			isShared = _scriptWriter.CountLevelNames(script, levelName) > (block is null ? 0 : 1);
		}

		if (!isShared && await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false) is { } language)
			edits.Add(_languageWriter.RemoveLevelName(DocumentUri.FromLocalPath(LanguageFile), language, levelName));

		return Merge(edits);
	}

	/// <summary>
	/// Creates the text of the <c>[Level]</c> block of a level, in the format that earlier TombIDE releases wrote.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The block, without a line break at its end.</returns>
	public static string CreateLevelBlock(LevelRegistration level)
	{
		string horizon = level.Horizon ? "ENABLED" : "DISABLED";

		return string.Join(
			"\r\n",
			"[Level]",
			$"Name= {level.LevelName}",
			"LoadCamera= 0, 0, 0, 0, 0, 0, 0",
			$"Horizon= {horizon}",
			$"Level= DATA\\{level.DataFileName.ToUpperInvariant()}, {level.AmbientSoundId}");
	}

	/// <summary>
	/// Merges the edits of several files into one.
	/// </summary>
	/// <param name="edits">The edits; a <see langword="null"/> entry changes nothing.</param>
	/// <returns>One edit with every change of every file.</returns>
	protected static WorkspaceEdit Merge(IEnumerable<WorkspaceEdit?> edits)
		=> new([.. edits.OfType<WorkspaceEdit>().SelectMany(static edit => edit.Changes)]);
}

/// <summary>
/// The script integration of TRNG: the IrisScript level requests, plus the plugin entry and the NG string that the plugin manager adds.
/// </summary>
public sealed class TrngScriptIntegration : IrisScriptIntegration, ITrngScriptIntegration
{
	/// <summary>
	/// Initializes a new instance of the <see cref="TrngScriptIntegration"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	public TrngScriptIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots)
		: base(workspace, snapshots, IrisScriptDialect.Trng)
	{
		_snapshotSource = snapshots;
	}

	private readonly IDocumentSnapshotSource _snapshotSource;

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken)
	{
		return await _snapshotSource.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is { } script
			? Merge([ScriptWriter.AddPluginEntry(DocumentUri.FromLocalPath(ScriptFile), script, pluginName)])
			: Merge([]);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> AddNgStringAsync(string text, CancellationToken cancellationToken)
	{
		return await _snapshotSource.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false) is { } language
			? Merge([LanguageWriter.AddNgString(DocumentUri.FromLocalPath(LanguageFile), language, text)])
			: Merge([]);
	}
}
