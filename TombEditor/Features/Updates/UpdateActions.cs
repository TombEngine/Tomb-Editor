#nullable enable

using Nickelony.Toolkit.SingleInstance;
using NLog;
using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using TombLib.Services;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Features.Updates;

/// <summary>
/// Help, Check for Updates: finds a newer release of the suite in the channel of the install, downloads it, asks the other tools to close, and
/// restarts Tomb Editor on the new version.
/// </summary>
public static class UpdateActions
{
    private const string Caption = "Check for Updates";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static bool s_running;

    /// <summary>
    /// Runs the check, and the update when the user agrees.
    /// </summary>
    /// <param name="owner">The main window.</param>
    /// <param name="editor">The editor, which shows the progress in its status messages.</param>
    /// <returns>The check.</returns>
    public static async Task CheckForUpdatesAsync(IWindowOwner owner, Editor editor)
    {
        if (s_running)
            return;

        s_running = true;

        try
        {
            await RunAsync(owner, editor);
        }
        finally
        {
            s_running = false;
        }
    }

    private static async Task RunAsync(IWindowOwner owner, Editor editor)
    {
        var updater = new SuiteUpdater();
        SuiteUpdateCheck check = await updater.CheckAsync();

        switch (check.State)
        {
            case SuiteUpdateState.NotInstalled:
                UserDialogs.Show(owner, "This copy of Tomb Editor was not installed by the Tomb Editor installer, so it cannot update itself.\n\n" +
                    "New versions are published at " + SuiteUpdater.RepositoryUrl + "/releases", Caption, DialogIcon.Information);
                return;

            case SuiteUpdateState.Failed:
                UserDialogs.Show(owner, "The check for updates failed: " + check.Error, Caption, DialogIcon.Warning);
                return;

            case SuiteUpdateState.UpToDate:
                UserDialogs.Show(owner, "Tomb Editor " + check.CurrentVersion + " is the newest version (" + updater.Channel + " channel).", Caption, DialogIcon.Information);
                return;
        }

        if (check.Update is null)
            return;

        if (UserDialogs.Show(owner, "Tomb Editor " + check.NewVersion + " is available (this is " + check.CurrentVersion + ").\n\n" +
            "Download and install it now? WadTool, SoundTool and TombIDE are asked to close, and Tomb Editor starts again on the new version.",
            Caption, DialogButtons.YesNo, DialogIcon.Question) != DialogChoice.Yes)
        {
            return;
        }

        try
        {
            editor.SendMessage("Downloading Tomb Editor " + check.NewVersion + "...", PopupType.Info);

            await updater.DownloadAsync(check.Update);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException)
        {
            s_logger.Warn(exception, "The update could not be downloaded.");
            UserDialogs.Show(owner, "The update could not be downloaded: " + exception.Message, Caption, DialogIcon.Warning);

            return;
        }

        SingleInstanceCloseResult closed = await SuiteUpdater.CloseOtherToolsAsync(SuiteCloseSlot.Current, "Updating Tomb Editor to " + check.NewVersion);

        if (!closed.CanProceed)
        {
            UserDialogs.Show(owner, "The update is downloaded, but these tools stay open:\n\n" + string.Join("\n", SuiteUpdater.DescribeStillOpen(closed)) +
                "\n\nClose them and check for updates again to install it.", Caption, DialogIcon.Warning);

            return;
        }

        if (!EditorActions.ContinueOnFileDrop(owner, "Update"))
            return;

        updater.ApplyAndRestart(check.Update);
    }
}
