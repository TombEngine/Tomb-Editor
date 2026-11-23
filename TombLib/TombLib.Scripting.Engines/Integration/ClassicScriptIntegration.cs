using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Syntaxes;
using TombLib.Scripting.ClassicScript.Writers;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Engines.Integration;

/// <summary>
/// The script integration of the engines that use ClassicScript (TR4 and, through <see cref="TrngScriptIntegration"/>, TRNG): it registers, renames and checks
/// levels in <c>Script.txt</c> and the default language file (plan T33, T34).
/// </summary>
/// <remarks>
/// <para>
/// It reads the files through the document snapshot source, so an open document answers with its unsaved text and a closed one is read from disk, and it
/// returns <see cref="WorkspaceEdit"/>s that the host applies as one undo step. A file the engine does not have (no main script file, no language file) is left
/// out of the edit instead of failing the request. The text of a level block is what the old <c>ScriptGenerator</c> wrote, unchanged.
/// </para>
/// </remarks>
public class ClassicScriptIntegration : IEngineScriptIntegration
{
	private readonly ScriptWorkspace _workspace;
	private readonly IDocumentSnapshotSource _snapshots;
	private readonly IClassicScriptCommandService _commands;
	private readonly ClassicScriptScriptWriter _scriptWriter;
	private readonly ClassicScriptLanguageFileWriter _languageWriter;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptIntegration"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	public ClassicScriptIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots)
		: this(workspace, snapshots, ClassicScriptDialect.Tr4)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptIntegration"/> class for a dialect.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	/// <param name="dialect">The dialect, which decides the mnemonic constants the writers know: plain TR4 script has the constants of its own language service, not the TRNG ones.</param>
	protected ClassicScriptIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots, ClassicScriptDialect dialect)
	{
		_workspace = workspace;
		_snapshots = snapshots;

		var lineService = new ClassicScriptLineService();
		var mnemonics = new ClassicScriptMnemonicCatalogService(ClassicScriptReferenceSource.Default, dialect);

		_commands = new ClassicScriptCommandService(lineService, mnemonics, new ClassicScriptSyntaxCatalogService());

		_scriptWriter = new ClassicScriptScriptWriter(_commands, new ClassicScriptIndexService(_commands, lineService, mnemonics), lineService);
		_languageWriter = new ClassicScriptLanguageFileWriter(_commands, lineService);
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
	protected ClassicScriptScriptWriter ScriptWriter => _scriptWriter;

	/// <summary>
	/// Gets the writer of the language file.
	/// </summary>
	protected ClassicScriptLanguageFileWriter LanguageWriter => _languageWriter;

	/// <inheritdoc/>
	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(levelName);

		ITextSnapshot? script = await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false);
		ITextSnapshot? language = await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false);

		return new LevelScriptStatus(
			script is not null && _commands.IsLevelScriptDefined(script, levelName),
			language is not null && _commands.IsLevelLanguageStringDefined(language, levelName));
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(level);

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
		ArgumentNullException.ThrowIfNull(oldName);
		ArgumentNullException.ThrowIfNull(newName);

		var edits = new List<WorkspaceEdit?>();

		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is { } script)
			edits.Add(_scriptWriter.RenameLevelScript(DocumentUri.FromLocalPath(ScriptFile), script, oldName, newName));

		if (await _snapshots.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false) is { } language)
			edits.Add(_languageWriter.RenameLanguageString(DocumentUri.FromLocalPath(LanguageFile), language, oldName, newName));

		return Merge(edits);
	}

	/// <summary>
	/// Creates the text of the <c>[Level]</c> block of a level, as the old script generator wrote it.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The block, without a line break at its end.</returns>
	public static string CreateLevelBlock(LevelRegistration level)
	{
		ArgumentNullException.ThrowIfNull(level);

		string horizon = level.Horizon ? "ENABLED" : "DISABLED";

		return string.Join(
			"\r\n",
			"[Level]",
			$"Name= {level.LevelName}",
			$"Level= DATA\\{level.DataFileName.ToUpperInvariant()}, {level.AmbientSoundId}",
			"LoadCamera= 0, 0, 0, 0, 0, 0, 0",
			$"Horizon= {horizon}");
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
/// The script integration of TRNG: the ClassicScript level requests, plus the plugin entry and the NG string that the plugin manager adds.
/// </summary>
public sealed class TrngScriptIntegration : ClassicScriptIntegration, ITrngScriptIntegration
{
	/// <summary>
	/// Initializes a new instance of the <see cref="TrngScriptIntegration"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	public TrngScriptIntegration(ScriptWorkspace workspace, IDocumentSnapshotSource snapshots)
		: base(workspace, snapshots, ClassicScriptDialect.Trng)
	{
		_snapshotSource = snapshots;
	}

	private readonly IDocumentSnapshotSource _snapshotSource;

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(pluginName);

		return await _snapshotSource.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is { } script
			? Merge([ScriptWriter.AddPluginEntry(DocumentUri.FromLocalPath(ScriptFile), script, pluginName)])
			: Merge([]);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> AddNgStringAsync(string text, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(text);

		return await _snapshotSource.GetSnapshotAsync(LanguageFile, cancellationToken).ConfigureAwait(false) is { } language
			? Merge([LanguageWriter.AddNgString(DocumentUri.FromLocalPath(LanguageFile), language, text)])
			: Merge([]);
	}
}
