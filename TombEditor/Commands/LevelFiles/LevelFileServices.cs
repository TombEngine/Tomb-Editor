#nullable enable

using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using TombEditor.Documents;
using TombEditor.LevelFiles;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The cores of the Level files group (<see cref="ILevelFileServices"/>), and the steps that New, Open, Import and Save of the menu run after their dialogs (<see cref="CreateLevel"/>,
/// <see cref="Install"/>, <see cref="InstallImported"/> and <see cref="WriteTo"/>), so an agent and the user reach a level file by the same path. The service lives as long as the program, because its methods
/// replace the level: it holds no state and asks the open session at each use.
/// </summary>
/// <param name="opener">Opens a level in place of the one that is open.</param>
/// <param name="sessions">Gives the level that is open.</param>
/// <param name="settings">Gives the options of the user.</param>
/// <param name="document">The document of the open level, which knows whether it has unsaved changes.</param>
/// <param name="newRooms">Divides the walls of the room of a new level, in the open level.</param>
/// <param name="recent">The recent files of the user, which an opened level and a level saved to a new file join.</param>
public sealed class LevelFileServices(
    ILevelOpener opener,
    ILevelSessionHost sessions,
    ISettings settings,
    ICurrent<ILevelDocument> document,
    ICurrent<NewRooms> newRooms,
    IRecentLevelFiles recent)
    : ILevelFileServices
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

    private const string UnsavedChangesMessage =
        "The level has unsaved changes that the command would drop. Ask the user whether to save them with level.save first or to lose them, "
        + "and run the command again with discardUnsavedChanges only after the user agreed to lose them.";

    private const string ChangedFileMessage =
        " was written by something else since the level was opened from it or saved to it, so saving the level would replace those changes. Ask the user: save the level to another file with path, "
        + "or run the command again with replaceChangedFile only after the user agreed to lose what is in the file.";

    private const string OpenElsewhereMessage =
        " is already open in another window of Tomb Editor, and the window that saves last would replace what the other one saved. Work on it in that window: list_instances names the window and "
        + "select_instance connects to it. A window that is not in the list has its agents turned off.";

    private const string FileDescription = "level file";
    private const string OldFileDescription = "old level file";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private Level Level
        => (sessions.Current ?? throw new InvalidOperationException("No level is open.")).Level;

    /// <summary>
    /// Gets the service for an editor that the caller has at hand: the dialogs of the user, which still take the editor.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <returns>The service.</returns>
    public static LevelFileServices For(Editor editor)
        => editor.Service<LevelFileServices>();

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

    /// <inheritdoc />
    public void CreateNew(TRVersion.Game? gameVersion, bool discardUnsavedChanges)
    {
        RequireCanReplaceLevel(discardUnsavedChanges);
        CreateLevel(gameVersion ?? settings.Get(GeneralSettings.DefaultGameVersion));
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Open(string? path, bool discardUnsavedChanges)
    {
        string fullPath = AgentFilePaths.RequireExistingFile(path, FileDescription, Extension);

        if (OpenLevelMark.IsOpenInAnotherWindow(fullPath, Level.Settings.LevelFilePath))
            throw new CommandRefusedException("The level \"" + fullPath + "\"" + OpenElsewhereMessage, PopupType.Warning);

        RequireCanReplaceLevel(discardUnsavedChanges);

        Level level = Load(fullPath);

        if (GetIncompatibility(level) is { } reason)
            throw new CommandRefusedException(reason, PopupType.Error);

        IReadOnlyList<string> warnings = Install(level, fullPath);
        return level.RepairMessage is { } repair ? [.. warnings, repair] : warnings;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Import(string? path, bool discardUnsavedChanges)
    {
        string fullPath = AgentFilePaths.RequireExistingFile(path, OldFileDescription, OldExtension);

        RequireCanReplaceLevel(discardUnsavedChanges);

        var warnings = new ImportWarnings();

        InstallImported(LoadOld(fullPath, warnings));
        return warnings.ToList();
    }

    /// <inheritdoc />
    public void Save(string? path, bool overwrite, bool replaceChangedFile)
    {
        RequireSavable();

        string? ownFile = Level.Settings.LevelFilePath is { Length: > 0 } file ? file : null;
        string target;

        if (string.IsNullOrWhiteSpace(path))
        {
            target = ownFile ?? throw new CommandInvalidArgumentsException("The level has no file yet: give the full path of the .prj2 file to save it to.");
        }
        else
        {
            target = AgentFilePaths.RequireWritablePath(path, FileDescription, Extension);

            if (!AgentFilePaths.AreSameFile(target, ownFile))
                AgentFilePaths.RequireFreeOrOverwrite(target, overwrite);
        }

        if (!replaceChangedFile && AgentFilePaths.AreSameFile(target, ownFile))
            RequireUnchanged(target);

        WriteTo(target);
    }

    /// <summary>
    /// Replaces the level with a new level of one room, with the walls of its border divided into a grid when the options say so. This is the step of New of the menu after its question.
    /// </summary>
    /// <param name="gameVersion">The game version of the new level.</param>
    public void CreateLevel(TRVersion.Game gameVersion)
    {
        opener.Open(Level.CreateSimpleLevel(gameVersion));
        GC.Collect(); // Clean up memory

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
    /// <returns>The warnings for the user: a level of a newer version of the editor lost data on load and is read-only, and a level with a damaged file misses the parts that could not be read. Empty when there are none.</returns>
    public IReadOnlyList<string> Install(Level level, string path)
    {
        BuildLighting(level);
        recent.Add(path);

        opener.Open(level);
        GC.Collect(); // Clean up memory
        document.Value.MarkSaved();

        if (level.Settings.HasUnknownData)
            return [NewerVersionWarning];

        return level.HasDamagedData ? [DamagedWarning] : [];
    }

    /// <summary>
    /// Makes a level that was imported from a file of the original level editor the level of the editor, with its lighting built. This is the step of Import of the menu after the file was read.
    /// </summary>
    /// <param name="level">The level.</param>
    public void InstallImported(Level level)
    {
        BuildLighting(level);

        opener.Open(level);
        GC.Collect(); // Clean up memory
    }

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
    /// Tells whether a file is there that the level was neither read from nor saved to. An imported level gets the name of a level file beside the old file, and a file of that name can hold other work.
    /// </summary>
    /// <param name="path">The file that the level names as its own, or <see langword="null"/> for a level without a file.</param>
    /// <returns>Whether saving the level would replace the file of another level.</returns>
    public bool IsFileOfAnotherLevel([NotNullWhen(true)] string? path)
        => Level.KnownFile is null && File.Exists(path);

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

        level.KnownFile = DiskFileStamp.Read(path);
        GC.Collect();

        if (isOtherFile)
        {
            recent.Add(path);
            document.Value.AnnounceFileName();
        }

        document.Value.MarkSaved();
    }

    private void BuildLighting(Level level)
    {
        bool isHighQuality = settings.Get(ViewportSettings.HighQualityLightPreview);

        foreach (Room room in level.ExistingRooms)
            room.RebuildLighting(isHighQuality);
    }

    // The rule of the question of New, Open and Import of the menu: unsaved changes would be lost, except in a read-only level, which cannot be saved anyway.
    private void RequireCanReplaceLevel(bool discardUnsavedChanges)
    {
        if (!discardUnsavedChanges && document.Value.HasUnsavedChanges && !Level.Settings.HasUnknownData)
            throw new CommandRefusedException(UnsavedChangesMessage, PopupType.Warning);
    }

    private void RequireUnchanged(string file)
    {
        if (DiskFileStamp.IsChanged(file, Level.KnownFile))
            throw new CommandRefusedException("The file \"" + file + "\"" + ChangedFileMessage, PopupType.Warning);
    }

    // An agent's level.open and level.import cannot be cancelled and hold the UI thread for the whole load: the level-file commands are synchronous, and the loader is not safe off the UI thread
    // on the agent path. The menu loads in the progress dialog on a worker thread instead.
    private static Level Load(string fullPath)
        => Read(fullPath, () => Prj2Loader.LoadFromPrj2(fullPath, new ProgressReporterSimple(), CancellationToken.None, new Prj2Loader.Settings()));

    private Level LoadOld(string fullPath, ImportWarnings warnings)
    {
        return Read(fullPath, () => PrjLoader.LoadFromPrj(
            fullPath, string.Empty, settings.Get(GeneralSettings.RespectFlybyPatchOnPrjImport), settings.Get(GeneralSettings.UseHalfPixelCorrectionOnPrjImport), warnings, CancellationToken.None));
    }

    private static Level Read(string fullPath, Func<Level> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "Unable to open \"" + fullPath + "\"");

            throw new InvalidOperationException("The level file could not be read: " + exception.Message, exception);
        }
    }
}
