#nullable enable

using CommunityToolkit.Mvvm.Messaging;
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
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.Workbench.Commands;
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
/// <param name="messenger">Tells the program that a level which was saved is about to be left.</param>
internal sealed class LevelFileDialogs(
    LevelFileServices files,
    ICurrent<ILevelDocument> document,
    ISettings settings,
    IRecentLevelFiles recent,
    INotificationService notifications,
    IMessenger messenger)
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
            MessageBoxOutcome.Yes => SaveAndTell(owner),
            _ => false
        };
    }

    /// <summary>Replaces the level with a new level.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="engine">The name of the engine (<see cref="EngineCatalog.GetName"/>), or <see langword="null"/> for the default game version of the settings.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd CreateNew(IWindowOwner? owner, string? engine = null)
    {
        if (!AskToSave(owner, "New level"))
            return CommandEnd.Cancelled;

        files.CreateLevel(engine is null ? settings.Get(GeneralSettings.DefaultGameVersion) : Enum.Parse<TRVersion.Game>(engine));

        return CommandEnd.Done;
    }

    /// <summary>Saves the level. A level that could not be written keeps its file name and its unsaved changes, and the user is told why.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="askForPath">Whether the user chooses the file; a level without a file asks always.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Save(IWindowOwner? owner, bool askForPath)
    {
        if (CommandRefusedException.Run(notifications, files.RequireSavable) is { IsDone: false } refusal)
            return refusal;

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
                    return CommandEnd.Cancelled;
            }
        }

        if (askForPath || string.IsNullOrEmpty(path))
            path = LevelFileDialog.BrowseFile(owner, null, path, "Save level", LevelSettings.FileFormatsLevel, null, true);

        return string.IsNullOrEmpty(path) ? CommandEnd.Cancelled : Write(owner, path);
    }

    /// <summary>Saves the level to another file, which becomes its file.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="path">The full path of the file, or <see langword="null"/> to let the user choose it.</param>
    /// <param name="replaces">Whether to write over a file that exists, or <see langword="null"/> to ask the user. The file of the level itself is written over without it, unless something else has changed it.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd SaveAs(IWindowOwner? owner, string? path = null, bool? replaces = null)
    {
        if (string.IsNullOrEmpty(path))
            return Save(owner, true);

        if (CommandRefusedException.Run(notifications, files.RequireSavable) is { IsDone: false } refusal)
            return refusal;

        path = Path.GetFullPath(path);

        // The window that asks for a file adds this end by itself.
        if (!path.EndsWith(LevelFileServices.Extension, StringComparison.OrdinalIgnoreCase))
            return CommandEnd.NotPossible($"The name of a level file ends with {LevelFileServices.Extension}: \"{path}\"");

        bool isOwnFile = string.Equals(path, LevelSettings.LevelFilePath, StringComparison.OrdinalIgnoreCase) && !files.IsFileOfAnotherLevel(path);

        return isOwnFile ? Write(owner, path, replaces) : FileReplacement.Ask(owner, path, replaces, "Save level") ?? Write(owner, path, replaces);
    }

    // Writes the level, after the question about a file that something else has changed.
    private CommandEnd Write(IWindowOwner? owner, string path, bool? replaces = null)
    {
        if (replaces != true && files.IsOwnFileChanged(path))
        {
            if (replaces == false)
                return CommandEnd.NotPossible(string.Format(AppLocalization.Instance["TombEditor.LevelFiles.ChangedFile"], path));

            if (!AskToReplaceChanged(owner, path))
                return CommandEnd.Cancelled;
        }

        try
        {
            files.WriteTo(path);
            return CommandEnd.Done;
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Unable to save to \"" + path + "\".");

            return Fail("There was an error while saving project file.\nException: " + exception.Message);
        }
    }

    /// <summary>Opens a level. The level of the editor stays as it is when the file cannot be read or is for another version of the editor.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="path">The full path of the file, or <see langword="null"/> to let the user choose it.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Open(IWindowOwner? owner, string? path = null)
    {
        if (!AskToSave(owner, OpenCaption))
            return CommandEnd.Cancelled;

        if (string.IsNullOrEmpty(path))
            path = LevelFileDialog.BrowseFile(owner, null, path, "Open Tomb Editor level", LevelSettings.FileFormatsLevel, null, false);

        if (string.IsNullOrEmpty(path) || !AskToOpenTwice(owner, path))
            return CommandEnd.Cancelled;

        try
        {
            Level? level = null;

            CommandEnd end = Run(owner, OpenCaption, true, true, (progress, cancellation) =>
            {
                var reporter = new LoadReporter(progress);

                level = Prj2Loader.LoadFromPrj2(path, reporter, cancellation, new Prj2Loader.Settings());
                reporter.AddTo(level);
            });

            if (!end.IsDone || level is null)
                return end;

            if (LevelFileServices.GetIncompatibility(level) is { } incompatibility)
            {
                UserDialogs.Show(owner, incompatibility, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

                return CommandEnd.Failed(incompatibility);
            }

            Install(owner, level, path);
            return CommandEnd.Done;
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Unable to open \"" + path + "\"");

            if (exception is FileNotFoundException)
            {
                recent.Remove(path);
                // The main window shows the recent files.
                document.Value.AnnounceFileName();

                return Fail("Project file not found!", PopupType.Warning);
            }

            return Fail("There was an error while opening project file. File may be in use or may be corrupted. \nException: " + exception.Message);
        }
    }

    /// <summary>Imports a level of the original level editor, which becomes a level without a file.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="path">The full path of the file, or <see langword="null"/> to let the user choose it. The user is asked for the options either way.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Import(IWindowOwner? owner, string? path = null)
    {
        if (!AskToSave(owner, OpenCaption))
            return CommandEnd.Cancelled;

        if (string.IsNullOrEmpty(path))
            path = LevelFileDialog.BrowseFile(owner, "Select PRJ to import", LevelSettings.FileFormatsLevelPrj, false);

        if (string.IsNullOrEmpty(path))
            return CommandEnd.Cancelled;

        var options = new ImportPrjWindowViewModel(path, settings.Get(GeneralSettings.RespectFlybyPatchOnPrjImport), settings.Get(GeneralSettings.UseHalfPixelCorrectionOnPrjImport));

        DialogHost.Show(options, owner);

        return options.DialogResult == true
            ? Import(owner, options.PrjPath, options.SoundsPath, options.RespectMousepatchOnFlybyHandling, options.UseHalfPixelCorrection)
            : CommandEnd.Cancelled;
    }

    /// <summary>Imports a level of the original level editor with the options of an extension. The user is asked about unsaved changes, and about files that cannot be loaded unless the import is unattended.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="values">The file and the options.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Import(IWindowOwner? owner, InteractiveCommandValues values)
    {
        if (values.Path is not { Length: > 0 } path)
            return Import(owner);

        if (new[] { path, values.Sounds }.FirstOrDefault(static file => !string.IsNullOrEmpty(file) && !File.Exists(file)) is { } missing)
            return CommandEnd.NotPossible($"There is no file \"{missing}\".");

        if (!AskToSave(owner, OpenCaption))
            return CommandEnd.Cancelled;

        return Import(owner, path, values.Sounds ?? string.Empty, values.RespectMousepatch ?? settings.Get(GeneralSettings.RespectFlybyPatchOnPrjImport),
            values.HalfPixelCorrection ?? settings.Get(GeneralSettings.UseHalfPixelCorrectionOnPrjImport), closesWhenDone: true, values.Unattended);
    }

    // Unattended, no window waits for the user: the one of the import closes in any case, and a file that cannot be loaded is a warning.
    private CommandEnd Import(
        IWindowOwner? owner, string path, string soundsPath, bool respectsMousepatch, bool usesHalfPixelCorrection, bool closesWhenDone = false, bool isUnattended = false)
    {
        Level? level = null;

        CommandEnd end = Run(owner, "Import PRJ", closesWhenDone, false, (progress, cancellation) =>
        {
            var reporter = new LoadReporter(progress, asks: !isUnattended);

            level = PrjLoader.LoadFromPrj(path, soundsPath, respectsMousepatch, usesHalfPixelCorrection, reporter, cancellation);
            reporter.AddTo(level);
        }, closesWhenFailed: isUnattended);

        if (end.IsDone && level is not null)
            files.InstallImported(level);

        return end;
    }

    /// <summary>Writes a copy of a level that the user chooses for the Tomb Engine, and opens the copy.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd ConvertToTombEngine(IWindowOwner? owner)
    {
        string? path = LevelFileDialog.BrowseFile(owner, "Select project to convert", LevelSettings.FileFormatsLevelPrj.Concat(LevelSettings.FileFormatsLevel), false);

        if (string.IsNullOrEmpty(path))
            return CommandEnd.Cancelled;

        string? converted = null;

        CommandEnd end = Run(owner, "TombEngine level converter", false, true, (progress, cancellation) => converted = TombEngineConverter.Start(path, progress, cancellation));

        return end.IsDone && !string.IsNullOrEmpty(converted) ? Open(owner, converted) : end;
    }

    // The extensions hear of a save in a turn of its own, when another level would be open already.
    private bool SaveAndTell(IWindowOwner? owner)
    {
        if (!Save(owner, false).IsDone)
            return false;

        messenger.Send<LevelLeavingMessage>();

        return true;
    }

    // Tells the user what went wrong.
    private CommandEnd Fail(string message, PopupType popup = PopupType.Error)
    {
        notifications.NotifyOrClear(message, popup);

        return CommandEnd.Failed(message);
    }

    private bool AskToOpenTwice(IWindowOwner? owner, string path)
        => !OpenLevelMark.IsOpenInAnotherWindow(path, LevelSettings.LevelFilePath)
            || UserDialogs.Show(owner, $"The level \"{path}\" is already open in another window of Tomb Editor.\nThe window that saves last replaces what the other one saved. Do you want to open it here too?",
                OpenCaption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes;

    private MessageBoxOutcome AskToReplace(IWindowOwner? owner, string path)
        => UserDialogs.Show(owner, $"The file \"{path}\" exists already, and this level was never saved to it.\nDo you want to replace it? Choose No to save to another file.",
            "Save level", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

    private static bool AskToReplaceChanged(IWindowOwner? owner, string path)
        => UserDialogs.Show(owner, string.Format(AppLocalization.Instance["TombEditor.LevelFiles.MsgChangedFile"], path), AppLocalization.Instance["TombEditor.LevelFiles.ChangedFileCaption"],
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes;

    private void Install(IWindowOwner? owner, Level level, string path)
    {
        // One popup takes the place of another.
        if (files.Install(level, path) is { Count: > 0 } warnings)
            notifications.Notify(string.Join("\n\n", warnings), PopupType.Warning);

        // The list of sectors is longer than a popup can hold.
        if (level.RepairMessage is { } repair)
            UserDialogs.Show(owner, repair, OpenCaption, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private CommandEnd Run(IWindowOwner? owner, string title, bool closesWhenDone, bool hidesProgress, Action<IProgressReporter, CancellationToken> work, bool closesWhenFailed = false)
    {
        var operation = new OperationDialogWindowViewModel(title, closesWhenDone, hidesProgress, work, closesWhenFailed: closesWhenFailed);

        DialogHost.Show(operation, owner);

        return operation.GetEnd();
    }
}
