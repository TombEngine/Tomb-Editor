using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.State;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Offers the old restore prompt once for the <c>*.backup</c> files that the WinForms studio left behind (plan T47f, parity inventory 12).
/// </summary>
/// <remarks>
/// <para>
/// The old studio wrote <c>&lt;file&gt;.backup</c> beside a changed file and deleted it when the text was saved or unchanged again, so a backup that is
/// still there belongs to a session that did not close properly. At the start the studio looks for them under the script folder and asks, as
/// WinForms did: "Looks like your previous Scripting Studio session was unsuccessfully closed. Would you like to restore the unsaved files?". Yes opens each
/// original file with the text of its backup as unsaved text (its draft keeps it from then on); No drops the backups. The new studio never writes a
/// <c>.backup</c> file (drafts replace them), so the backups are sent to the recycle bin after the answer, whichever it was: the prompt is offered once, and
/// nothing is lost for good. A backup whose original file is gone is skipped and sent to the bin too.
/// </para>
/// <para>
/// A startup step of the documents slice, so it runs before the session of the project is restored: the main script opens after the prompt when no tab
/// is restored, as WinForms opened its first file after <c>CheckPreviousSession</c>.
/// </para>
/// </remarks>
internal sealed class LegacyBackupRestore(
	DocumentSession documents,
	IScriptingStudioProjectSource source,
	DocumentPrompts prompts,
	IRecycleBin recycleBin,
	ILogger<LegacyBackupRestore> logger) : IStudioStartupStep
{
	/// <summary>
	/// The extension of the backup files of the old studio.
	/// </summary>
	public const string BackupExtension = ".backup";

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Load;

	/// <inheritdoc/>
	public async Task StartAsync(CancellationToken cancellationToken)
	{
		string[] backups = FindBackups();

		if (backups.Length == 0)
			return;

		bool restore = await prompts.AskRestoreSessionAsync(cancellationToken).ConfigureAwait(true);

		if (restore)
		{
			foreach (string backup in backups)
				await RestoreAsync(backup, cancellationToken).ConfigureAwait(true);
		}

		// Offered once: the new studio keeps drafts and writes no backup file, so a backup left here would ask again at every start.
		foreach (string backup in backups)
			Discard(backup);
	}

	private string[] FindBackups()
	{
		string folder = source.ScriptFolder;

		if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
			return [];

		try
		{
			return
			[
				.. Directory
					.EnumerateFiles(folder, "*" + BackupExtension, SearchOption.AllDirectories)
					.Where(path => path.EndsWith(BackupExtension, StringComparison.OrdinalIgnoreCase) && !ProjectStateFolder.IsInStateFolder(path, source.ProjectRoot))
					.Order(StringComparer.OrdinalIgnoreCase)
			];
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			logger.LogWarning(exception, "The script folder {Folder} could not be searched for backup files of the old studio.", folder);

			return [];
		}
	}

	private async Task RestoreAsync(string backup, CancellationToken cancellationToken)
	{
		// The original is the backup without its last extension ("Script.txt.backup" belongs to "Script.txt").
		string original = backup[..^BackupExtension.Length];

		if (!File.Exists(original))
		{
			logger.LogWarning("The backup {Backup} belongs to a file that no longer exists, so it is not restored.", backup);

			return;
		}

		try
		{
			string text = TextFileCodec.Decode(await File.ReadAllBytesAsync(backup, cancellationToken).ConfigureAwait(true), DocumentFormats.Candidates, out _, out _);

			if (await documents.OpenAsync(original, activate: false, cancellationToken: cancellationToken).ConfigureAwait(true) is not { } tab
				|| !documents.Store.TryGetSnapshot(tab.DocumentUri, out DocumentSnapshot? snapshot))
			{
				logger.LogWarning("The file {File} could not be opened to restore its backup.", original);

				return;
			}

			// The tab stays dirty: the text of the backup replaces the text of the file, and the user saves it or not.
			if (snapshot.Content != text)
				_ = await documents.Coordinator.ReplaceAsync(new DocumentReplaceRequest(snapshot.Identity, text, snapshot.FileFormat), cancellationToken).ConfigureAwait(true);

			logger.LogInformation("The unsaved text of {File} was restored from the backup of the old studio.", original);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.DecoderFallbackException)
		{
			logger.LogWarning(exception, "The backup {Backup} could not be read, so it is not restored.", backup);
		}
	}

	private void Discard(string backup)
	{
		try
		{
			recycleBin.Move(backup);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			logger.LogWarning(exception, "The backup {Backup} could not be sent to the recycle bin.", backup);
		}
	}
}
