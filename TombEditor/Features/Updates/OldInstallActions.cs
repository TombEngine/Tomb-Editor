#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
        var removal = new OldInstallRemoval(Path.Combine(SuiteUserData.SharedFolder, OldInstallRemoval.StateFileName), installFolder);

        removal.FinishInterrupted();

        // The settings come first: until they are copied, the old install is still where they are.
        if (removal.Stage is not OldInstallStage.None || !SuiteDataMigration.HasMigrated(SuiteUserData.Root, SuiteUserData.TombEditor))
            return;

        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string installRoot = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(installFolder)) ?? installFolder;

        OldInstallScan? scan;

        try
        {
            scan = await Task.Run(() => OldInstallScanner.FindFirst(LegacyInstallLocator.FindNsisFoldersForCurrentMachine(), installFolder, SuiteUserData.Root,
                [installRoot, documents, profile]));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A file that cannot be read cannot be kept either: the next start looks again.
            s_logger.Info(exception, "The old install could not be read, so its removal is not offered.");

            return;
        }

        if (scan is null)
            return;

        string backup = OldInstallScanner.GetBackupFolder(documents, path => Directory.Exists(path) || File.Exists(path));

        removal.RecordOffered(scan.Folder);

        if (UserDialogs.Show(owner, DescribeOffer(scan, backup), Caption, DialogButtons.YesNo, DialogIcon.Question) != DialogChoice.Yes)
            return;

        OldInstallResult result = await removal.RemoveAsync(scan.Folder, scan.Saved, backup);

        UserDialogs.Show(owner, DescribeResult(result, scan.Folder), Caption,
            result.Outcome is OldInstallOutcome.Removed ? DialogIcon.Information : DialogIcon.Warning);
    }

    private static string DescribeOffer(OldInstallScan scan, string backup)
    {
        var text = new StringBuilder();

        text.Append("An install of an earlier version of Tomb Editor is still in ").Append(scan.Folder).Append(". This version copied its settings when ")
            .Append("it first started, so the old install is not needed anymore.\n\n");

        text.Append("Remove it now? Its own uninstaller runs, and Windows asks for administrator rights first. It deletes the program files it ")
            .Append("installed, its ").Append(string.Join(", ", OldInstallScanner.FoldersDeletedWhole)).Append(" folders, its logs, shortcuts and ")
            .Append("file types, and the settings of old versions in %LocalAppData%\\TombEditor, \\WadTool and \\SoundTool, which this version does ")
            .Append("not use. Tomb Editor then registers its own file types and shortcuts again.");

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
