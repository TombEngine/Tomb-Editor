using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.TRX.Services;
using TombLib.Scripting.TRX.Writers;

namespace TombLib.Scripting.Engines.Integration;

/// <summary>
/// The script integration of the TRX engines (TR1X, TR2X, TR3X): it registers, renames and checks levels in <c>gameflow.json5</c> (plan T33, T34, T41).
/// </summary>
/// <remarks>
/// <para>
/// Registration is one positional insert into the <c>levels</c> array (<see cref="TrxScriptWriter.RegisterLevelScript"/>): the file is never reserialized, every other
/// byte stays. When the array or its last level cannot be found unambiguously the request fails with an <see cref="InvalidOperationException"/> that names the
/// reason (a missing file too), a warning is logged, and nothing changes, so the caller can tell the user that the level was not added to the script. Rename keeps the title-only
/// edit. A TRX project has no language file, so the string flag of the status follows the script flag.
/// </para>
/// </remarks>
public sealed class TrxScriptIntegration : IEngineScriptIntegration
{
	private static readonly Regex s_levelComment = new(@"^\s*//\s*(?:Level\s+)?\d+\s*[:.]\s*(?<name>.+?)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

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

	/// <inheritdoc/>
	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(levelName);

		ITextSnapshot? script = await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false);
		bool defined = script is not null && IsDefined(script, levelName);

		return new LevelScriptStatus(defined, defined);
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(level);

		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is not { } script)
		{
			_logger.LogWarning("The level {Level} was not added: {File} was not found.", level.LevelName, ScriptFile);

			// A missing game flow file is a failure the user must hear about, as an ambiguous one is, not a silent success.
			throw new InvalidOperationException($"The level '{level.LevelName}' was not added to the script: {Path.GetFileName(ScriptFile)} was not found.");
		}

		TrxRegistrationResult result = _writer.RegisterLevelScript(DocumentUri.FromLocalPath(ScriptFile), script, level);

		if (result.Edit is { } edit)
			return edit;

		_logger.LogWarning("The level {Level} was not added to {File}: {Reason}", level.LevelName, ScriptFile, result.Failure);

		throw new InvalidOperationException($"The level '{level.LevelName}' was not added to the script: {result.Failure}");
	}

	/// <inheritdoc/>
	public async Task<WorkspaceEdit> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(oldName);
		ArgumentNullException.ThrowIfNull(newName);

		if (await _snapshots.GetSnapshotAsync(ScriptFile, cancellationToken).ConfigureAwait(false) is not { } script)
			return new WorkspaceEdit([]);

		return _writer.RenameLevelScript(DocumentUri.FromLocalPath(ScriptFile), script, oldName, newName) ?? new WorkspaceEdit([]);
	}

	// A level is named by its title property or, as the template of the engine does, by the comment above it.
	private bool IsDefined(ITextSnapshot script, string levelName)
	{
		if (_documents.IsLevelScriptDefined(script, levelName))
			return true;

		foreach (ITextLine line in script.Lines)
		{
			if (s_levelComment.Match(script.GetText(line.Offset, line.Length)) is { Success: true } match && match.Groups["name"].Value == levelName)
				return true;
		}

		return false;
	}
}
