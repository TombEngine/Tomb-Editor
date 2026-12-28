#nullable enable

using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Documents;
using TombEditor.Features.Dialogs.ImportPrj;
using TombEditor.Features.Dialogs.Operation;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.Workbench.Settings;

namespace TombEditor.LevelFiles;

/// <summary>
/// Creates, opens, imports, converts and saves the level of the editor for the user: it asks about unsaved changes, lets the user choose the file and shows the progress. What happens to the level and to its file is the
/// work of <see cref="LevelFileServices"/>. The dialogs live as long as the program, because their methods replace the level, and ask for the open one at each use.
/// </summary>
/// <param name="files">Creates, opens and saves the level after the questions.</param>
/// <param name="document">The document of the open level, which knows whether it has unsaved changes.</param>
/// <param name="settings">Gives the options of the user.</param>
/// <param name="recent">The recent files of the user, which a file that is gone leaves.</param>
/// <param name="notifications">Shows messages to the user.</param>
internal sealed class LevelFileDialogs(
    LevelFileServices files,
    ICurrent<ILevelDocument> document,
    ISettings settings,
    IRecentLevelFiles recent,
    INotificationService notifications)
{
    private const string OpenCaption = "Open level";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private LevelSettings LevelSettings
        => document.Value.Level.Settings;

    /// <summary>Asks whether to save the unsaved changes before they are lost, and saves them. A read-only level cannot be saved, so its changes are not asked about.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="caption">The caption of the question, which is what the user is about to do.</param>
    /// <returns><see langword="false"/> when the user canceled or the level could not be saved, so that nothing may replace or close it.</returns>
    public bool AskToSave(IWindowOwner? owner, string caption)
    {
        if (!document.Value.HasUnsavedChanges || LevelSettings.HasUnknownData)
            return true;

        return UserDialogs.Show(owner, "Your unsaved changes will be lost. Do you want to save?", caption, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) switch
        {
            MessageBoxOutcome.No => true,
            MessageBoxOutcome.Yes => Save(owner, false),
            _ => false
        };
    }

    /// <summary>Replaces the level with a new level of the default game version of the settings.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    public void CreateNew(IWindowOwner? owner)
    {
        if (AskToSave(owner, "New level"))
            files.CreateLevel(settings.Get(GeneralSettings.DefaultGameVersion));
    }

    /// <summary>Saves the level. A level that could not be written keeps its file name and its unsaved changes, and the user is told why.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="askForPath">Whether the user chooses the file; a level without a file asks always.</param>
    /// <returns>Whether the level was saved.</returns>
    public bool Save(IWindowOwner? owner, bool askForPath)
    {
        if (CommandRefusedException.ReportOn(notifications, files.RequireSavable))
            return false;

        string? path = LevelSettings.LevelFilePath;

        if (!askForPath && files.IsFileOfAnotherLevel(path))
        {
            switch (AskToReplace(owner, path))
            {
                case MessageBoxOutcome.Yes:
                    break;

                case MessageBoxOutcome.No:
                    askForPath = true;
                    break;

                default:
                    return false;
            }
        }

        if (askForPath || string.IsNullOrEmpty(path))
            path = LevelFileDialog.BrowseFile(owner, null, path, "Save level", LevelSettings.FileFormatsLevel, null, true);

        if (string.IsNullOrEmpty(path))
            return false;

        try
        {
            files.WriteTo(path);
            return true;
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Unable to save to \"" + path + "\".");
            notifications.NotifyOrClear("There was an error while saving project file.\nException: " + exception.Message, PopupType.Error);
            return false;
        }
    }

    /// <summary>Opens a level. The level of the editor stays as it is when the file cannot be read or is for another version of the editor.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="path">The full path of the file, or <see langword="null"/> to let the user choose it.</param>
    /// <returns>Whether the level was opened.</returns>
    public bool Open(IWindowOwner? owner, string? path = null)
    {
        if (!AskToSave(owner, OpenCaption))
            return false;

        if (string.IsNullOrEmpty(path))
            path = LevelFileDialog.BrowseFile(owner, null, path, "Open Tomb Editor level", LevelSettings.FileFormatsLevel, null, false);

        if (string.IsNullOrEmpty(path) || !AskToOpenTwice(owner, path))
            return false;

        try
        {
            Level? level = null;

            if (!Run(owner, OpenCaption, true, true, (progress, cancellation) => level = Prj2Loader.LoadFromPrj2(path, progress, cancellation, new Prj2Loader.Settings())) || level is null)
                return false;

            if (LevelFileServices.GetIncompatibility(level) is { } incompatibility)
            {
                UserDialogs.Show(owner, incompatibility, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            Install(owner, level, path);
            return true;
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Unable to open \"" + path + "\"");

            if (exception is FileNotFoundException)
            {
                recent.Remove(path);
                notifications.NotifyOrClear("Project file not found!", PopupType.Warning);

                // The main window shows the recent files.
                document.Value.AnnounceFileName();
            }
            else
            {
                notifications.NotifyOrClear("There was an error while opening project file. File may be in use or may be corrupted. \nException: " + exception.Message, PopupType.Error);
            }

            return false;
        }
    }

    /// <summary>Imports a level of the original level editor, which becomes a level without a file.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="path">The full path of the file, or <see langword="null"/> to let the user choose it.</param>
    public void Import(IWindowOwner? owner, string? path = null)
    {
        if (!AskToSave(owner, OpenCaption))
            return;

        if (string.IsNullOrEmpty(path))
            path = LevelFileDialog.BrowseFile(owner, "Select PRJ to import", LevelSettings.FileFormatsLevelPrj, false);

        if (string.IsNullOrEmpty(path))
            return;

        var options = new ImportPrjWindowViewModel(path, settings.Get(GeneralSettings.RespectFlybyPatchOnPrjImport), settings.Get(GeneralSettings.UseHalfPixelCorrectionOnPrjImport));

        DialogHost.Show(options, owner);

        if (options.DialogResult != true)
            return;

        Level? level = null;

        bool isImported = Run(owner, "Import PRJ", false, false, (progress, cancellation) => level = PrjLoader.LoadFromPrj(
            options.PrjPath, options.SoundsPath, options.RespectMousepatchOnFlybyHandling, options.UseHalfPixelCorrection, progress, cancellation));

        if (isImported && level is not null)
            files.InstallImported(level);
    }

    /// <summary>Writes a copy of a level that the user chooses for the Tomb Engine, and opens the copy.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    public void ConvertToTombEngine(IWindowOwner? owner)
    {
        string? path = LevelFileDialog.BrowseFile(owner, "Select project to convert", LevelSettings.FileFormatsLevelPrj.Concat(LevelSettings.FileFormatsLevel), false);

        if (string.IsNullOrEmpty(path))
            return;

        string? converted = null;

        if (Run(owner, "TombEngine level converter", false, true, (progress, cancellation) => converted = TombEngineConverter.Start(path, progress, cancellation)) && !string.IsNullOrEmpty(converted))
            Open(owner, converted);
    }

    private bool AskToOpenTwice(IWindowOwner? owner, string path)
        => !OpenLevelMark.IsOpenInAnotherWindow(path, LevelSettings.LevelFilePath)
            || UserDialogs.Show(owner, $"The level \"{path}\" is already open in another window of Tomb Editor.\nThe window that saves last replaces what the other one saved. Do you want to open it here too?",
                OpenCaption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes;

    private MessageBoxOutcome AskToReplace(IWindowOwner? owner, string path)
        => UserDialogs.Show(owner, $"The file \"{path}\" exists already, and this level was never saved to it.\nDo you want to replace it? Choose No to save to another file.",
            "Save level", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

    private void Install(IWindowOwner? owner, Level level, string path)
    {
        // One popup takes the place of another.
        if (files.Install(level, path) is { Count: > 0 } warnings)
            notifications.Notify(string.Join("\n\n", warnings), PopupType.Warning);

        // The list of sectors is longer than a popup can hold.
        if (level.RepairMessage is { } repair)
            UserDialogs.Show(owner, repair, OpenCaption, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private bool Run(IWindowOwner? owner, string title, bool closesWhenDone, bool hidesProgress, Action<IProgressReporter, CancellationToken> work)
    {
        var operation = new OperationDialogWindowViewModel(title, closesWhenDone, hidesProgress, work);

        DialogHost.Show(operation, owner);
        return operation.DialogResult == true;
    }
}
