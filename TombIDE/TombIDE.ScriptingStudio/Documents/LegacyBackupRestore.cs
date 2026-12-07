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
/// <c>.backup</c> file (drafts replace them), so a backup that has served its purpose goes to the recycle bin and the prompt is offered once: after No, every
/// backup; after Yes, the backups that were restored and the ones whose original file is gone (nothing to restore). A backup whose restore failed (it could not be
/// read, or its file could not be opened) stays where it is, because it may be the only copy of the text, and the question comes back at the next start.
/// </para>
/// <para>
/// A backup is never deleted for good. On a volume with no recycle bin (a network share, a removable drive) the shell would delete it without a word, so the user
/// is asked first, and the backups stay when the answer is No.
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
		List<string> settled = [];

		foreach (string backup in backups)
		{
			if (!restore || await RestoreAsync(backup, cancellationToken).ConfigureAwait(true))
				settled.Add(backup);
		}

		// Offered once: the new studio keeps drafts and writes no backup file, so a backup left here would ask again at every start.
		await DiscardAsync(settled, cancellationToken).ConfigureAwait(true);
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

	// Returns whether the backup is settled: its text was restored, or its file is gone and there is nothing to restore it to.
	private async Task<bool> RestoreAsync(string backup, CancellationToken cancellationToken)
	{
		// The original is the backup without its last extension ("Script.txt.backup" belongs to "Script.txt").
		string original = backup[..^BackupExtension.Length];

		if (!File.Exists(original))
		{
			logger.LogWarning("The backup {Backup} belongs to a file that no longer exists, so it is not restored.", backup);

			return true;
		}

		try
		{
			string text = TextFileCodec.Decode(await File.ReadAllBytesAsync(backup, cancellationToken).ConfigureAwait(true), DocumentFormats.Candidates, out _, out _);

			if (await documents.OpenAsync(original, activate: false, cancellationToken: cancellationToken).ConfigureAwait(true) is not { } tab
				|| !documents.Store.TryGetSnapshot(tab.DocumentUri, out DocumentSnapshot? snapshot))
			{
				logger.LogWarning("The file {File} could not be opened to restore its backup, so the backup stays.", original);

				return false;
			}

			// The tab stays dirty: the text of the backup replaces the text of the file, and the user saves it or not.
			if (snapshot.Content != text)
				_ = await documents.Coordinator.ReplaceAsync(new DocumentReplaceRequest(snapshot.Identity, text, snapshot.FileFormat), cancellationToken).ConfigureAwait(true);

			logger.LogInformation("The unsaved text of {File} was restored from the backup of the old studio.", original);

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.DecoderFallbackException or EncodingUnavailableException)
		{
			logger.LogWarning(exception, "The backup {Backup} could not be read, so it is not restored and stays.", backup);

			return false;
		}
	}

	private async Task DiscardAsync(IReadOnlyList<string> backups, CancellationToken cancellationToken)
	{
		List<string> withoutBin = [];

		foreach (string backup in backups)
		{
			if (recycleBin.CanRecycle(backup))
				Discard(backup);
			else
				withoutBin.Add(backup);
		}

		if (withoutBin.Count == 0)
			return;

		// The shell would erase these without a word, so only a yes from the user deletes them.
		if (!await prompts.AskDeleteBackupsPermanentlyAsync(withoutBin, cancellationToken).ConfigureAwait(true))
		{
			logger.LogInformation("{Count} backup file(s) of the old studio stay, because their volume has no recycle bin and the user did not agree to delete them.", withoutBin.Count);

			return;
		}

		foreach (string backup in withoutBin)
		{
			try
			{
				File.Delete(backup);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				logger.LogWarning(exception, "The backup {Backup} could not be deleted.", backup);
			}
		}
	}

	private void Discard(string backup)
	{
		try
		{
			recycleBin.Move(backup);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or OperationCanceledException)
		{
			// A cancelled system dialog throws too; the other backups are still handled.
			logger.LogWarning(exception, "The backup {Backup} could not be sent to the recycle bin.", backup);
		}
	}
}
