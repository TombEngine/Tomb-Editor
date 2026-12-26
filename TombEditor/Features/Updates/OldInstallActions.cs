#nullable enable

using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TombLib.Services;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Features.Updates;

/// <summary>
/// The hand-off from an install of the old NSIS installer: once, after the first start of an installed copy copied the old settings, Tomb Editor
/// offers to run the uninstaller of the old install. The files that the uninstaller would take with it and this version does not ship are copied to
/// the documents first, and the files it leaves alone are listed.
/// </summary>
public static class OldInstallActions
{
    private const string Caption = "Old Install of Tomb Editor";
    private const int MaxListedLines = 12;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Offers the removal when an old install is there and the offer was never made. A failure is logged, never shown or thrown: the offer is not
    /// something the user asked for.
    /// </summary>
    /// <param name="owner">The main window.</param>
    /// <returns>The offer.</returns>
    public static async Task OfferRemovalAsync(IWindowOwner owner)
    {
        try
        {
            await RunAsync(owner);
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "The removal of the old install failed.");
        }
    }

    private static async Task RunAsync(IWindowOwner owner)
    {
        // A test or a trial run with its own user data, a portable copy and a build folder never touch an install of the machine.
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SuiteUserData.EnvironmentVariable)) || !OldInstallRemoval.RunsFromInstall())
            return;

        string installFolder = AppContext.BaseDirectory;
        string installRoot = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(installFolder)) ?? installFolder;

        // The state belongs to this machine, beside the install, not to a roaming profile.
        var removal = new OldInstallRemoval(Path.Combine(installRoot, OldInstallRemoval.StateFileName), installFolder);

        removal.FinishInterrupted();

        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        OldInstallScan? scan = await FindOfferAsync(removal, SuiteUserData.Root, installFolder, installRoot, documents);

        if (scan is null)
            return;

        string backup = OldInstallScanner.GetBackupFolder(documents, path => Directory.Exists(path) || File.Exists(path));

        while (true)
        {
            if (UserDialogs.Show(owner, DescribeOffer(scan, backup), Caption, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
                return;

            // The question may have been open for a long time: what the uninstaller would take is read again, and a change is asked about.
            OldInstallScan? fresh = await ScanAsync(installFolder, installRoot, documents);

            if (fresh is null || !fresh.Folder.Equals(scan.Folder, StringComparison.OrdinalIgnoreCase))
            {
                string message = "The old install in " + scan.Folder + " could not be read again, so it was not removed.";

                UserDialogs.Show(owner, message, Caption, MessageBoxIcon.Warning);

                return;
            }

            bool unchanged = fresh.Saved.SequenceEqual(scan.Saved, StringComparer.OrdinalIgnoreCase)
                && fresh.Kept.SequenceEqual(scan.Kept, StringComparer.OrdinalIgnoreCase);

            scan = fresh;

            if (unchanged)
                break;
        }

        OldInstallResult result = await removal.RemoveAsync(scan.Folder, scan.Saved, backup);
        MessageBoxIcon icon = result.Outcome is OldInstallOutcome.Removed ? MessageBoxIcon.Information : MessageBoxIcon.Warning;

        UserDialogs.Show(owner, DescribeResult(result, scan.Folder), Caption, icon);
    }

    /// <summary>
    /// Decides whether the removal of an old install is offered now, and finds what it would take. Nothing is offered while the removal is under way or was decided, nor while the settings
    /// migration is not done for every tool (TombIDE included): the old install is still where those settings are, and its removal would delete what was not copied.
    /// </summary>
    /// <param name="removal">The state of the removal.</param>
    /// <param name="userDataRoot">The root of the user data of the suite.</param>
    /// <param name="installFolder">The folder of the running install.</param>
    /// <param name="installRoot">The folder that holds the running install.</param>
    /// <param name="documents">The documents of the user.</param>
    /// <returns>The old install and its files, or <see langword="null"/> when there is nothing to offer now.</returns>
    internal static async Task<OldInstallScan?> FindOfferAsync(OldInstallRemoval removal, string userDataRoot, string installFolder, string installRoot, string documents)
    {
        if (removal.Stage is not OldInstallStage.None)
            return null;

        // The settings come first.
        IReadOnlyList<string> incomplete = SuiteDataMigration.FindIncompleteMigrations(userDataRoot);

        if (incomplete.Count > 0)
        {
            s_logger.Warn("The removal of the old install is not offered: the settings migration is not done for {0}.", string.Join(", ", incomplete));

            return null;
        }

        OldInstallScan? scan = await ScanAsync(installFolder, installRoot, documents);

        // Another start of Tomb Editor may be offering it right now: only the one that records the offer asks.
        return scan is not null && removal.TryRecordOffered(scan.Folder) ? scan : null;
    }

    // Finds the old install and sorts its files, off the UI thread. A trial run names its own old install (TOMBEDITOR_LEGACY_INSTALL_DIR).
    private static async Task<OldInstallScan?> ScanAsync(string installFolder, string installRoot, string documents)
    {
        string? named = Environment.GetEnvironmentVariable(SuiteDataMigration.LegacyInstallEnvironmentVariable);

        IReadOnlyList<string> candidates = string.IsNullOrWhiteSpace(named)
            ? LegacyInstallLocator.FindNsisFoldersForCurrentMachine()
            : LegacyInstallLocator.FindNsisFolders(null, named.Trim().Trim('"'), Directory.Exists);

        try
        {
            return await Task.Run(() => OldInstallScanner.FindFirst(candidates, installFolder, SuiteUserData.Root, [installRoot], [documents]));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A file that cannot be read cannot be kept either: nothing is offered.
            s_logger.Info(exception, "The old install could not be read, so its removal is not offered.");

            return null;
        }
    }

    private static string DescribeOffer(OldInstallScan scan, string backup)
    {
        var text = new StringBuilder();

        text.Append("An install of an earlier version of Tomb Editor is still in ").Append(scan.Folder)
            .Append(". This version copied its settings when it first started, so the old install is not needed anymore.\n\n");

        text.Append("Remove it now? Its own uninstaller runs, and Windows asks for administrator rights first. It deletes the program files it ")
            .Append("installed, its ").Append(string.Join(", ", OldInstallScanner.FoldersDeletedWhole)).Append(" folders, its logs, shortcuts and ")
            .Append("file types, and the settings of old versions in %LocalAppData%\\TombEditor, \\WadTool, \\SoundTool and \\ScriptEditor, which ")
            .Append("this version does not use. Tomb Editor then registers its own file types and shortcuts again.");

        if (scan.Saved.Count > 0)
        {
            text.Append("\n\nThese files in those folders are not part of this version. They are copied to ").Append(backup).Append(" first (")
                .Append(FormatSize(scan.SavedBytes)).Append("):\n");

            AppendLines(text, OldInstallScanner.Summarize(scan.Saved, MaxListedLines));
        }

        if (scan.Kept.Count > 0)
        {
            text.Append("\n\nThese files are not the uninstaller's, so they stay in ").Append(scan.Folder).Append(":\n");

            AppendLines(text, OldInstallScanner.Summarize(scan.Kept, MaxListedLines));
        }

        text.Append("\n\nYou are asked once. No, or no to the administrator prompt, leaves the old install as it is.");

        return text.ToString();
    }

    private static string DescribeResult(OldInstallResult result, string folder)
    {
        var text = new StringBuilder();

        switch (result.Outcome)
        {
            case OldInstallOutcome.Removed:
                text.Append("The old install is removed.");
                break;

            case OldInstallOutcome.Failed:
                text.Append("The old install was not removed: ").Append(result.Error);
                break;

            case OldInstallOutcome.Unknown:
                text.Append("The uninstaller of the old install started, but Tomb Editor could not follow it. When it is done, start Tomb Editor ")
                    .Append("again to put its file types and shortcuts back.");
                break;

            default:
                text.Append("The old install was not removed.");
                break;
        }

        if (result.BackupFolder is not null)
            text.Append("\n\nThe files of its folders that are not part of this version are copied to ").Append(result.BackupFolder).Append('.');

        if (result.Outcome is OldInstallOutcome.Removed && result.FolderRemains)
            text.Append("\n\n").Append(folder).Append(" still holds the files that were not the uninstaller's.");

        return text.ToString();
    }

    private static void AppendLines(StringBuilder text, IReadOnlyList<string> lines)
    {
        foreach (string line in lines)
            text.Append("\n    ").Append(line);
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024 * 1024)
            return Math.Max(1, (bytes + 1023) / 1024) + " KB";

        return (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
    }
}
