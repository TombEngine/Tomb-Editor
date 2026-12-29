#nullable enable

using Microsoft.Win32;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Wad.ModelFiles;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.ExportModel;
using WadTool.Notifications;
using WadTool.Operations;

namespace WadTool.Services;

/// <summary>The export of a whole model from the main window and the animation editor: asks what to write and where, and runs the core of <see cref="WadModelFiles"/>.</summary>
internal static class ModelFilePrompts
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Asks for the format, the animations and the file, and writes the model on the thread pool.</summary>
    /// <param name="wad">The wad of the moveable, whose folder the dialog starts in.</param>
    /// <param name="moveable">The moveable with all its animations.</param>
    /// <param name="selected">The animations that the user has selected, or an empty list.</param>
    /// <param name="configuration">The configuration, which remembers the scale that was used last.</param>
    /// <param name="notifications">The notifications of the window, which tell the result.</param>
    /// <param name="owner">The owner of the dialogs.</param>
    /// <returns>How it ended; the file is written after that (<see cref="CommandEnd.InBackground"/>).</returns>
    public static CommandEnd Export(Wad2 wad, WadMoveable moveable, IReadOnlyList<WadAnimation> selected, Configuration configuration, INotificationService notifications, IWindowOwner owner)
    {
        if (moveable.Bones.Count == 0)
        {
            const string message = "The model has no bones, so there is nothing to export.";

            notifications.Notify(message, PopupType.Error);

            return CommandEnd.NotPossible(message);
        }

        var viewModel = new ExportModelWindowViewModel(wad, moveable, selected, configuration.GeometryIO_LastUsedGeometryExportPresetName, new LocalizationService());

        DialogHost.Show(viewModel, owner);

        if (viewModel.DialogResult != true || AskFile(wad, moveable, viewModel.SelectedFormat, owner) is not { } fileName)
            return CommandEnd.Cancelled;

        configuration.GeometryIO_LastUsedGeometryExportPresetName = viewModel.SelectedScale.Name;

        return CommandEnd.InBackground(ExportInBackground(WadModelFiles.Prepare(wad, moveable, viewModel.GetAnimations(), fileName, viewModel.SelectedScale.Settings), notifications));
    }

    /// <summary>Runs an export on the thread pool, and tells the user its result through the synchronization context of the calling thread.</summary>
    /// <param name="export">The export of <see cref="WadModelFiles.Prepare"/>.</param>
    /// <param name="notifications">The notifications of the window that started the export.</param>
    /// <returns>The export, which completes after the result is posted and never faults, with how it ended.</returns>
    /// <exception cref="InvalidOperationException">The calling thread has no synchronization context.</exception>
    public static Task<CommandEnd> ExportInBackground(Func<ModelExportOutcome> export, INotificationService notifications)
    {
        var context = SynchronizationContext.Current
            ?? throw new InvalidOperationException("A model export must start on a thread with a synchronization context, such as the UI thread.");

        return Task.Run(() =>
        {
            try
            {
                var outcome = export();
                context.Post(_ => notifications.Notify(Describe(outcome), PopupType.Info), null);

                return CommandEnd.Done;
            }
            catch (Exception exception)
            {
                s_logger.Error(exception, "Exporting a model to a 3D file failed.");
                context.Post(_ => notifications.Notify(exception.Message, PopupType.Error), null);

                return CommandEnd.Failed(exception.Message);
            }
        });
    }

    private static string Describe(ModelExportOutcome outcome)
    {
        string text = string.Format(
            AppLocalization.Instance[outcome.AnimationCount == 0 ? "WadTool.ExportModel.MsgExported" : "WadTool.ExportModel.MsgExportedWithAnimations"],
            Path.GetFileName(outcome.Path),
            outcome.AnimationCount);

        // The window told the other notes before.
        return outcome.SkippedNote is { } note ? text + "\n" + note : text;
    }

    // The exporters handle only paths of a narrow character set, so the dialog asks again until the path is one of those.
    private static string? AskFile(Wad2 wad, WadMoveable moveable, FileFormat format, IWindowOwner owner)
    {
        while (true)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Export 3D model",
                InitialDirectory = PathC.GetDirectoryNameTry(wad.FileName),
                Filter = new[] { format }.GetFilter(true),
                AddExtension = true,
                DefaultExt = format.Extensions[0],
                FileName = MoveableFile.GetFileName(moveable.Id.ShortName(wad.GameVersion))
            };

            if (dialog.ShowDialog(owner) != true)
                return null;

            // The extension that the user writes chooses the format, as everywhere else.
            if (dialog.FileName.IsANSI())
                return MoveableFile.FileExtensions.Matches(dialog.FileName) ? dialog.FileName : dialog.FileName + "." + format.Extensions[0];

            UserDialogs.NonANSIFilePathError(owner);
        }
    }
}
