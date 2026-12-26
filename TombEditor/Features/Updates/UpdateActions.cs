#nullable enable

using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.SingleInstance;
using NLog;
using System;
using System.Threading.Tasks;
using TombEditor.Notifications;
using TombLib.Services;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Features.Updates;

/// <summary>
/// Help, Check for Updates: finds a newer release of the suite in the channel of the install, downloads it, asks to save the work of Tomb Editor,
/// asks the other tools to close, and restarts Tomb Editor on the new version.
/// </summary>
public static class UpdateActions
{
    private const string Caption = "Check for updates";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static bool s_running;

    /// <summary>
    /// Runs the check, and the update when the user agrees. A failure is shown to the user, never thrown.
    /// </summary>
    /// <param name="owner">The main window.</param>
    /// <param name="notifications">Shows the progress to the user.</param>
    /// <param name="askToSave">Asks to save unsaved changes and tells whether the main window may close.</param>
    /// <param name="closeForUpdate">Closes the main window without asking again, after the user saved or discarded the work.</param>
    /// <returns>The check.</returns>
    public static async Task CheckForUpdatesAsync(IWindowOwner owner, INotificationService notifications, Func<bool> askToSave, Action closeForUpdate)
    {
        if (s_running)
            return;

        s_running = true;

        try
        {
            await RunAsync(owner, notifications, askToSave, closeForUpdate);
        }
        catch (Exception exception)
        {
            // The menu handler is the boundary of the UI: a bad feed or install is reported, not a crash.
            s_logger.Error(exception, "The update failed.");
            UserDialogs.Show(owner, "The update failed: " + exception.Message, Caption, MessageBoxIcon.Warning);
        }
        finally
        {
            s_running = false;
        }
    }

    private static async Task RunAsync(IWindowOwner owner, INotificationService notifications, Func<bool> askToSave, Action closeForUpdate)
    {
        var updater = new SuiteUpdater();
        SuiteUpdateCheck check = await updater.CheckAsync();

        switch (check.State)
        {
            case SuiteUpdateState.NotInstalled:
                UserDialogs.Show(owner, "This copy of Tomb Editor was not installed by the Tomb Editor installer, so it cannot update itself.\n\n" +
                    "New versions are published at " + SuiteUpdater.RepositoryUrl + "/releases", Caption, MessageBoxIcon.Information);
                return;

            case SuiteUpdateState.Failed:
                UserDialogs.Show(owner, "The check for updates failed: " + check.Error, Caption, MessageBoxIcon.Warning);
                return;

            case SuiteUpdateState.UpToDate:
                UserDialogs.Show(owner, "Tomb Editor " + check.CurrentVersion + " is the newest version (" + updater.Channel + " channel).", Caption, MessageBoxIcon.Information);
                return;
        }

        if (check.Update is null)
            return;

        if (UserDialogs.Show(owner, "Tomb Editor " + check.NewVersion + " is available (this is " + check.CurrentVersion + ").\n\n" +
            "Download and install it now? Tomb Editor asks to save your level, WadTool, SoundTool and TombIDE are asked to close, and Tomb Editor " +
            "starts again on the new version.", Caption, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
        {
            return;
        }

        notifications.Notify("Downloading Tomb Editor " + check.NewVersion + "...", PopupType.Info);
        await updater.DownloadAsync(check.Update);

        // The own work first: a cancel here leaves the other tools open.
        if (!askToSave())
            return;

        SingleInstanceCloseResult closed = await SuiteUpdater.CloseOtherToolsAsync(SuiteCloseSlot.Current, "Updating Tomb Editor to " + check.NewVersion);

        if (!closed.CanProceed)
        {
            UserDialogs.Show(owner, "The update is downloaded, but these tools stay open:\n\n" + string.Join("\n", SuiteUpdater.DescribeStillOpen(closed)) +
                "\n\nClose them and check for updates again to install it.", Caption, MessageBoxIcon.Warning);

            return;
        }

        // The level may have changed while the other tools answered: it is asked about once more, right before the close.
        if (!askToSave())
        {
            UserDialogs.Show(owner, "The other tools are closed, but the update is not installed. Check for updates again to install it.", Caption, MessageBoxIcon.Information);

            return;
        }

        // The window closes as on any exit, so the layout and the settings are saved; Main applies the update last.
        updater.ApplyOnExit(check.Update, restart: true);
        closeForUpdate();
    }
}
