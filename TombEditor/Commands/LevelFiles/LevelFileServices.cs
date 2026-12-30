#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Windows.Threading;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Undo;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Files;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Extensions;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The steps that New, Open, Import and Save of the menu run after their dialogs (<see cref="CreateLevel"/>, <see cref="Install"/>, <see cref="InstallImported"/> and
/// <see cref="WriteTo"/>). The service lives as long as the program, because its methods
/// replace the level: it holds no state and asks the open session at each use.
/// </summary>
/// <param name="opener">Opens a level in place of the one that is open.</param>
/// <param name="sessions">Gives the level that is open.</param>
/// <param name="settings">Gives the options of the user.</param>
/// <param name="document">The document of the open level, which knows whether it has unsaved changes.</param>
/// <param name="undo">The undo history of the open level.</param>
/// <param name="log">Notes the saves of the open level.</param>
/// <param name="messenger">Tells the program of a save.</param>
/// <param name="newRooms">Divides the walls of the room of a new level, in the open level.</param>
/// <param name="recent">The recent files of the user, which an opened level and a level saved to a new file join.</param>
/// <param name="missingExtensions">Words the warning about data of extensions that do not run, or <see langword="null"/> without extensions.</param>
public sealed class LevelFileServices(
    ILevelOpener opener,
    ILevelSessionHost sessions,
    ISettings settings,
    ICurrent<ILevelDocument> document,
    ICurrent<EditorUndoManager> undo,
    ICurrent<LevelHistoryLog> log,
    IMessenger messenger,
    ICurrent<NewRooms> newRooms,
    IRecentLevelFiles recent,
    MissingExtensionNotice? missingExtensions = null)
{
    /// <summary>The extension of a level file of the editor, with its dot.</summary>
    public const string Extension = ".prj2";

    /// <summary>The extension of a level file of the original level editor, with its dot.</summary>
    public const string OldExtension = ".prj";

    /// <summary>Why a level of a newer version of the editor cannot be saved.</summary>
    public const string ReadOnlyMessage = "Project is in read-only mode because it was created in newer version of Tomb Editor.\nUse newest Tomb Editor version to edit and save this project.";

    /// <summary>The warning of a level of a newer version of the editor, whose unknown data was dropped on load.</summary>
    public const string NewerVersionWarning = "This project was created in newer version of Tomb Editor.\nSome data was lost. Project is in read-only mode.";

    /// <summary>The warning of a level whose file is damaged, so that parts of it were left out on load.</summary>
    public const string DamagedWarning = "Parts of this project are damaged and could not be read.\nIf you save it over its file, they are lost for good. Save it under another name and keep the original file.";

    /// <summary>Why a level of the old sound system cannot be opened.</summary>
    public const string IncompatibleMessage = "This project is not compatible with this Tomb Editor version.\nUse version 1.3.15 or earlier and re-save this project in it.";

    /// <summary>The refusal of a project whose game version is a number that names no engine.</summary>
    /// <param name="version">The number.</param>
    /// <returns>The message.</returns>
    public static string UnknownGameVersionMessage(TRVersion.Game version)
        => $"This project is for a game version that this Tomb Editor version does not know (number {(long)version}).\nUse newest Tomb Editor version to open this project.";

    private Level Level
        => (sessions.Current ?? throw new InvalidOperationException("No level is open.")).Level;

    /// <summary>
    /// Tells why a level that was read from a file cannot be opened in this version of the editor.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>The reason, or <see langword="null"/> when the level can be opened.</returns>
    /// <remarks>A number of 0 or below, which only a damaged file holds, is no reason: the level opens, and the user gives it a game version in the level settings.</remarks>
    public static string? GetIncompatibility(Level level)
    {
        if (level.Settings.SoundSystem != SoundSystem.Xml)
            return IncompatibleMessage;

        TRVersion.Game version = level.Settings.GameVersion;

        return version > 0 && !Enum.IsDefined(version) ? UnknownGameVersionMessage(version) : null;
    }

    /// <summary>
    /// Replaces the level with a new level of one room, with the walls of its border divided into a grid when the options say so. This is the step of New of the menu after its question.
    /// </summary>
    /// <param name="gameVersion">The game version of the new level.</param>
    public void CreateLevel(TRVersion.Game gameVersion)
    {
        opener.Open(Level.CreateSimpleLevel(gameVersion));
        CollectClosedLevelLater();

        // Make border wall grids, as in dxtre3d
        if (settings.Get(GeneralSettings.GridNewRoom))
            newRooms.Value.GridWalls(Level.Rooms[0], Level.Rooms[0].LocalArea);
    }

    /// <summary>
    /// Makes a level that was read from a file the level of the editor: its lighting is built, the file joins the recent files, and the level has no unsaved changes. This is the step of
    /// Open of the menu after the file was read and checked with <see cref="GetIncompatibility"/>.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="path">The full path of the file that it was read from.</param>
    /// <returns>The warnings for the user: a level of a newer version of the editor lost data on load and is read-only, a level with a damaged file misses the parts that could not be read, one with data of extensions that do not run names them, and one with nodes whose functions no node catalog has names those. Empty when there are none.</returns>
    public IReadOnlyList<string> Install(Level level, string path)
    {
        BuildLighting(level);
        recent.Add(path);

        opener.Open(level);
        CollectClosedLevelLater();
        document.Value.MarkSaved();

        (string Id, string Name)[] keepers = [.. level.ExtensionParts.Parts.Select(static part => (part.Id, part.Name))];
        string? nodes = MissingNodeFunctions.Find(level.Settings.AllEventSets) is { Count: > 0 } functions
            ? "No node catalog has these functions, which nodes of the level use: " + string.Join(", ", functions) + ".\nThe nodes are kept as they are. An extension that is not installed or not turned on may have the functions."
            : null;

        level.LoadWarnings = [.. level.LoadWarnings ?? [], .. new[] { missingExtensions?.Describe(keepers), nodes }.OfType<string>()];

        if (level.Settings.HasUnknownData)
            return [NewerVersionWarning];

        return [.. new[] { level.HasDamagedData ? DamagedWarning : null, missingExtensions?.Describe(path, keepers), nodes }.OfType<string>()];
    }

    /// <summary>
    /// Makes a level that was imported from a file of the original level editor the level of the editor, with its lighting built. This is the step of Import of the menu after the file was read.
    /// </summary>
    /// <param name="level">The level.</param>
    public void InstallImported(Level level)
    {
        BuildLighting(level);
        level.LoadWarnings ??= [];

        opener.Open(level);
        CollectClosedLevelLater();
    }

    // The command that is running and the views hold the level that was open until they are done, so a collection has to wait for an idle program. It runs beside the program, and the window answers.
    private static void CollectClosedLevelLater()
        => Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(static () => GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false)));

    /// <summary>
    /// Refuses a level that cannot be saved: a level of a newer version of the editor, whose data that this version does not know was dropped on load.
    /// </summary>
    /// <exception cref="CommandRefusedException">The level is read-only.</exception>
    public void RequireSavable()
    {
        if (Level.Settings.HasUnknownData)
            throw new CommandRefusedException(ReadOnlyMessage, PopupType.Warning);
    }

    /// <summary>
    /// Tells whether a file is there that the level was neither read from nor saved to. An imported level gets the name of a level file beside the old file, and the level settings can name any file, so a file of that name can hold other work.
    /// </summary>
    /// <param name="path">The file that the level names as its own, or <see langword="null"/> for a level without a file.</param>
    /// <returns>Whether saving the level would replace the file of another level.</returns>
    public bool IsFileOfAnotherLevel([NotNullWhen(true)] string? path)
        => File.Exists(path) && !FilePaths.AreSameFile(Level.KnownFile?.Path, path);

    /// <summary>
    /// Tells whether something else has written the file of the level since the level was read from it or saved to it last, such as another window or a program that keeps folders in step.
    /// </summary>
    /// <param name="path">The full path of the file that a save would write.</param>
    /// <returns><see langword="true"/> when the file is the one of the level and has changed; <see langword="false"/> for another file (<see cref="IsFileOfAnotherLevel"/>), and for a file that is gone.</returns>
    public bool IsOwnFileChanged(string path)
        => FilePaths.AreSameFile(Level.KnownFile?.Path, path) && DiskFileStamp.IsChanged(path, Level.KnownFile);

    /// <summary>
    /// Writes the level to a file. A file other than the file of the level becomes its file and joins the recent files; the level has no unsaved changes afterwards. This is the step of
    /// Save and Save as of the menu after the dialog.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <exception cref="CommandRefusedException">The level is read-only.</exception>
    public void WriteTo(string path)
    {
        RequireSavable();

        Level level = Level;

        bool isOtherFile = level.Settings.LevelFilePath != path;

        // Before the level is written: the file must find the wads, the textures and the other files from its own folder.
        // A backup reads the paths in the background, and must see them all of one place.
        lock (level)
        {
            LevelFileMove move = LevelFileMove.Apply(level.Settings, path);

            try
            {
                Prj2Writer.SaveToPrj2(path, level);
            }
            catch
            {
                move.Revert();
                throw;
            }
        }

        level.KnownFile = DiskFileStamp.Read(path);
        GC.Collect();

        if (isOtherFile)
        {
            recent.Add(path);
            document.Value.AnnounceFileName();
        }

        // The file has what a tool that still works has changed so far, so that is a step before the save and not taken back any more.
        undo.Value.Bridge.ReleaseHeld();
        log.Value.Add(LevelHistoryKind.Saved, path);
        document.Value.MarkSaved();
        messenger.Send<LevelSavedMessage>();
    }

    private void BuildLighting(Level level)
    {
        bool isHighQuality = settings.Get(ViewportSettings.HighQualityLightPreview);

        foreach (Room room in level.ExistingRooms)
            room.RebuildLighting(isHighQuality);
    }
}
