#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using WadTool.Documents;
using WadTool.Sessions;
using WadTool.Settings;

namespace WadTool.Operations;

/// <summary>
/// Creates, opens and saves wads without a dialog: the operations of <c>wad.new</c>, <c>wad.open</c>, <c>wad.save</c> and <c>wad.convertToTombEngine</c>, and the steps that New, Open and Save of the main window take
/// after they have asked. They never ask: what the window would ask (the unsaved changes, the file) is an argument, and a run of a command that would need another answer fails with an
/// exception and changes nothing.
/// </summary>
/// <remarks>
/// <para>
/// A new or opened destination replaces the wad of the user, which ends its session and with it its undo history (<see cref="History.WadHistory"/>). The first save of a wad that has
/// no file reloads it from the file that was written, which ends the history too.
/// </para>
/// <para>
/// A wad that replaces the destination is marked unsaved, as a change of the destination is, so Save As follows it; a wad that was read from its file, or that was made new, is marked
/// saved right after. Every wad that takes a role goes through <see cref="Replace"/>.
/// </para>
/// </remarks>
public sealed class WadFileService
{
    private const string ChangedFileMessage =
        " was written by something else since the wad was opened from it or saved to it, so saving the wad would replace those changes. Ask the user: save the wad to another file with path, "
        + "or run the command again with replaceChangedFile only after the user agreed to lose what is in the file.";

    private readonly IWadWorkspace _workspace;
    private readonly WadToolSettingsSession _settings;

    /// <summary>Initializes a new instance of the <see cref="WadFileService"/> class.</summary>
    /// <param name="workspace">The open wads, whose roles the operations fill and whose destination they save.</param>
    /// <param name="settings">The settings session: its configuration says how a file is read, and its list of the recent wads gets every destination opened or saved.</param>
    public WadFileService(IWadWorkspace workspace, WadToolSettingsSession settings)
    {
        _workspace = workspace;
        _settings = settings;
    }

    /// <summary>Makes a new empty destination wad.</summary>
    /// <param name="gameVersion">The game version: one of the native versions that the New window offers.</param>
    /// <param name="discardUnsavedChanges">Whether the unsaved changes of the destination may be dropped.</param>
    /// <exception cref="ArgumentException">The game version is not one that a new wad can have.</exception>
    /// <exception cref="InvalidOperationException">The destination has unsaved changes and <paramref name="discardUnsavedChanges"/> is <see langword="false"/>.</exception>
    public void CreateNew(TRVersion.Game gameVersion, bool discardUnsavedChanges)
    {
        if (!TRVersion.NativeVersions.Contains(gameVersion))
            throw new ArgumentException("A new wad is for one of " + string.Join(", ", TRVersion.NativeVersions) + ", not " + gameVersion + ".");

        RequireCanReplaceDestination(discardUnsavedChanges);

        if (Replace(WadArea.Destination, new Wad2 { GameVersion = gameVersion }) is { } session)
            WadDocumentState.Of(session).MarkSaved();
    }

    /// <summary>Makes a new empty destination wad that stays marked unsaved, so the title shows it and closing asks about it: the wad that the program starts with when the options ask for one.</summary>
    /// <param name="gameVersion">The game version.</param>
    public void CreateUntitled(TRVersion.Game gameVersion)
        => Replace(WadArea.Destination, new Wad2 { GameVersion = gameVersion });

    /// <summary>
    /// Converts the destination wad of an older game to a wad of the newer engine, which becomes the destination without a file. No file is written, so the older wad stays as it was saved.
    /// </summary>
    /// <param name="referenceWadPath">The reference wad of the newer engine.</param>
    /// <param name="discardUnsavedChanges">Whether the unsaved changes of the destination may be dropped.</param>
    /// <returns>The wad that was converted and the slot that each of its objects went to, or <see langword="null"/> for an object that has none.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, it is of the newer engine already or has unsaved changes that may not be dropped, or the conversion failed.</exception>
    internal (Wad2 Older, IReadOnlyList<(IWadObjectId From, IWadObjectId? To)> Objects) ConvertToTombEngine(string referenceWadPath, bool discardUnsavedChanges)
    {
        var older = _workspace.Destination?.Wad ?? throw new InvalidOperationException("No destination wad is open.");

        if (EngineSpec.OfOrUnknown(older.GameVersion).Wads.HasTombEngineSlots)
            throw new InvalidOperationException("The destination wad is a Tomb Engine wad already.");

        RequireCanReplaceDestination(discardUnsavedChanges);

        Wad2 converted;

        try
        {
            converted = WadEngineConversion.ToTombEngine(older, referenceWadPath);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException("The wad could not be converted: " + exception.Message, exception);
        }

        _ = Replace(WadArea.Destination, converted);

        return (older, WadEngineConversion.Plan(older));
    }

    /// <summary>Opens a file as the destination or the source wad.</summary>
    /// <param name="path">The file: a wad2, a legacy wad or a level of the classic games.</param>
    /// <param name="area">Where to open it.</param>
    /// <param name="discardUnsavedChanges">Whether the unsaved changes of the destination may be dropped.</param>
    /// <returns>The warnings of the load; empty when there are none.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The path is not a full path to a file that exists.</exception>
    /// <exception cref="InvalidOperationException">The destination has unsaved changes that may not be dropped, or the file could not be read.</exception>
    public IReadOnlyList<string> Open(string? path, WadArea area, bool discardUnsavedChanges)
    {
        string fullPath = AgentFilePaths.RequireExistingFile(path, "file");

        if (area == WadArea.Destination)
            RequireCanReplaceDestination(discardUnsavedChanges);

        var wad = WadFiles.Load(fullPath, _settings.Configuration.Tool_AllowTRNGDecryption);
        IReadOnlyList<string> warnings = [];

        if (wad.HasUnknownData)
            warnings = ["The wad2 is of a newer version of WadTool, and data that this version does not know was lost on load: do not save it over its file."];
        else if (wad.HasDamagedData)
            warnings = ["Parts of the wad2 are damaged and could not be read: do not save it over its file."];

        Install(area, wad, fullPath);

        return warnings;
    }

    /// <summary>Saves the destination wad to a wad2 file.</summary>
    /// <param name="path">The file, or <see langword="null"/> for the file of the wad with the wad2 extension.</param>
    /// <param name="overwrite">Whether an existing file other than the file of the wad may be replaced.</param>
    /// <param name="replaceChangedFile">Whether the file of the wad may be replaced when something else wrote it since the wad was opened from it or saved to it.</param>
    /// <returns>The file that was written.</returns>
    /// <exception cref="ArgumentException">No path was given for a wad without a file.</exception>
    /// <exception cref="CommandInvalidArgumentsException">The path is not a full .wad2 path in a folder that exists, or the file exists and may not be replaced.</exception>
    /// <exception cref="InvalidOperationException">No destination wad is open, the file of the wad has changed and may not be replaced, or the file could not be written or read back.</exception>
    public string Save(string? path, bool overwrite, bool replaceChangedFile)
    {
        var wad = _workspace.Destination?.Wad ?? throw new InvalidOperationException("No destination wad is open.");
        string? ownFile = OwnFile(wad);
        string target;

        if (string.IsNullOrWhiteSpace(path))
        {
            target = ownFile ?? throw new ArgumentException("The destination wad has no file yet: give the full path of the .wad2 file to save it to.");
        }
        else
        {
            target = AgentFilePaths.RequireWritablePath(path, "wad2 file", WadFiles.Wad2Extension);

            if (!AgentFilePaths.AreSameFile(target, ownFile))
                AgentFilePaths.RequireFreeOrOverwrite(target, overwrite);
        }

        if (!replaceChangedFile && IsOwnFileChanged(wad, target))
            throw new InvalidOperationException("The file \"" + target + "\"" + ChangedFileMessage);

        Write(wad, target);

        return target;
    }

    /// <summary>Tells whether a save would replace what something else wrote to the file of a wad since the wad was opened from it or saved to it.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="path">The file that the save would write.</param>
    /// <returns><see langword="true"/> when the file is the one of the wad and has changed; <see langword="false"/> for another file, and for a file that is gone.</returns>
    internal static bool IsOwnFileChanged(Wad2 wad, string path)
        => AgentFilePaths.AreSameFile(path, OwnFile(wad)) && DiskFileStamp.IsChanged(path, wad.KnownFile);

    /// <summary>
    /// Writes a wad to a wad2 file: the save of <c>wad.save</c> and of Save, Save As and the conversion of the window, after the path is known. A wad that had no file is read back from
    /// the file as the destination, so it is what a later open would give; the written wad takes the file, the destination is marked saved, and a file other than the wad's own goes to
    /// the list of the recent wads.
    /// </summary>
    /// <param name="wad">The wad: the destination, or a wad without a file (a converted one) that becomes the destination.</param>
    /// <param name="path">The file.</param>
    /// <exception cref="InvalidOperationException">The file could not be written or read back; the message says why.</exception>
    internal void Write(Wad2 wad, string path)
    {
        string? ownFile = OwnFile(wad);

        WadFiles.Save(wad, path);

        if (ownFile is null)
            Replace(WadArea.Destination, WadFiles.Load(path, _settings.Configuration.Tool_AllowTRNGDecryption));

        wad.FileName = path;
        MarkDestinationSaved();

        if (!AgentFilePaths.AreSameFile(path, ownFile))
            _settings.AddRecentFile(path);
    }

    /// <summary>Reads a wad file, as Open of the window does: the questions of a legacy wad about the files it misses go to the user.</summary>
    /// <param name="path">The file: a wad2, a legacy wad or a level of the classic games.</param>
    /// <param name="loadQuestions">What answers the questions of the load.</param>
    /// <returns>The wad.</returns>
    /// <exception cref="OperationCanceledException">The user canceled a question of the load.</exception>
    /// <exception cref="Exception">The file could not be read; the exception of the reader comes out as it is.</exception>
    internal Wad2 Read(string path, IDialogHandler loadQuestions)
        => Wad2.ImportFromFile(path, true, loadQuestions, _settings.Configuration.Tool_AllowTRNGDecryption);

    /// <summary>
    /// Puts a wad that was read from a file into a role. A destination becomes the wad of the user, marked saved, and its file goes to the list of the recent wads; a source of a legacy
    /// format keeps the path of its file, which the window shows (it is never saved).
    /// </summary>
    /// <param name="area">The role.</param>
    /// <param name="wad">The wad.</param>
    /// <param name="path">The file that the wad was read from.</param>
    internal void Install(WadArea area, Wad2 wad, string path)
    {
        if (area == WadArea.Destination)
        {
            Replace(WadArea.Destination, wad);
            MarkDestinationSaved();
            _settings.AddRecentFile(path);
        }
        else
        {
            if (!WadFiles.IsWad2(path))
                wad.FileName = path;

            Replace(WadArea.Source, wad);
        }
    }

    /// <summary>Puts a wad into a role, or empties the role. A destination that another wad replaces is marked unsaved, as a change of the destination is.</summary>
    /// <param name="area">The role.</param>
    /// <param name="wad">The wad, or <see langword="null"/> to close the role.</param>
    /// <returns>The session of the wad, or <see langword="null"/> when the role is empty.</returns>
    internal WadSession? Replace(WadArea area, Wad2? wad)
    {
        if (_workspace.Get(area) is { } current && current.Wad == wad)
            return current;

        if (wad is null)
        {
            _workspace.Close(area);
            return null;
        }

        WadSession session = _workspace.Open(area, wad);

        if (area == WadArea.Destination)
            WadDocumentState.Of(session).MarkUnsaved();

        return session;
    }

    // The wad2 file that a save of a wad writes when no other file is given, or null for a wad that has none.
    private static string? OwnFile(Wad2 wad)
        => string.IsNullOrWhiteSpace(wad.FileName) ? null : Path.GetFullPath(Path.ChangeExtension(wad.FileName, WadFiles.Wad2Extension));

    private void MarkDestinationSaved()
    {
        if (_workspace.Destination is { } destination)
            WadDocumentState.Of(destination).MarkSaved();
    }

    // The rule of the questions of New and Open: a destination with objects that has changes, or no file, would lose work.
    private void RequireCanReplaceDestination(bool discardUnsavedChanges)
    {
        if (discardUnsavedChanges || _workspace.Destination is not { Wad.WadIsEmpty: false } destination)
            return;

        if (WadDocumentState.Of(destination).NeedsSave)
            throw new InvalidOperationException("The destination wad has unsaved changes. Save it with wad.save first, or run the command again with discardUnsavedChanges after the user agreed to lose them.");
    }
}
