#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using WadTool.Settings;

namespace WadTool.Operations;

/// <summary>
/// Creates, opens and saves wads without a dialog: the operations of <c>wad.new</c>, <c>wad.open</c> and <c>wad.save</c>. They never ask: what the window would ask (the unsaved changes, the
/// file) is an argument, and a run that would need another answer fails with an exception and changes nothing.
/// </summary>
/// <remarks>
/// A new or opened destination replaces the wad of the user, which ends its session and with it its undo history (<see cref="History.WadHistory"/>), as New and Open of the window do. The first save of a wad that has
/// no file reloads it from the file that was written, as Save of the window does, which ends the history too.
/// </remarks>
public sealed class WadFileService
{
    private readonly WadToolClass _tool;
    private readonly WadToolSettingsSession _settings;

    /// <summary>Initializes a new instance of the <see cref="WadFileService"/> class.</summary>
    /// <param name="tool">The tool object whose wads the operations replace and save.</param>
    /// <param name="settings">The settings session: its configuration says how a file is read, and its list of the recent wads gets every destination opened or saved.</param>
    public WadFileService(WadToolClass tool, WadToolSettingsSession settings)
    {
        _tool = tool;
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

        _tool.DestinationWad = new Wad2 { GameVersion = gameVersion };
        _tool.ToggleUnsavedChanges(false);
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
        IReadOnlyList<string> warnings = wad.HasUnknownData
            ? ["The wad2 is of a newer version of WadTool, and data that this version does not know was lost on load: do not save it over its file."]
            : [];

        if (area == WadArea.Destination)
        {
            _tool.DestinationWad = wad;
            _tool.ToggleUnsavedChanges(false);
            _settings.AddRecentFile(fullPath);
        }
        else
        {
            // A legacy source keeps its path, which the window shows; it is never saved.
            if (!WadFiles.IsWad2(fullPath))
                wad.FileName = fullPath;

            _tool.SourceWad = wad;
        }

        return warnings;
    }

    /// <summary>Saves the destination wad to a wad2 file.</summary>
    /// <param name="path">The file, or <see langword="null"/> for the file of the wad with the wad2 extension.</param>
    /// <param name="overwrite">Whether an existing file other than the file of the wad may be replaced.</param>
    /// <returns>The file that was written.</returns>
    /// <exception cref="ArgumentException">No path was given for a wad without a file.</exception>
    /// <exception cref="CommandInvalidArgumentsException">The path is not a full .wad2 path in a folder that exists, or the file exists and may not be replaced.</exception>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the file could not be written or read back.</exception>
    public string Save(string? path, bool overwrite)
    {
        var wad = _tool.DestinationWad ?? throw new InvalidOperationException("No destination wad is open.");
        string? ownFile = string.IsNullOrWhiteSpace(wad.FileName) ? null : Path.GetFullPath(Path.ChangeExtension(wad.FileName, "wad2"));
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

        bool hadFile = ownFile is not null;

        WadFiles.Save(wad, target);

        // A wad that had no file is read back from the file, as the save of the window does, so it is what a later open would give.
        if (!hadFile)
            _tool.DestinationWad = WadFiles.Load(target, _settings.Configuration.Tool_AllowTRNGDecryption);
        else
            wad.FileName = target;

        _tool.ToggleUnsavedChanges(false);

        if (!AgentFilePaths.AreSameFile(target, ownFile))
            _settings.AddRecentFile(target);

        return target;
    }

    // The rule of the questions of New and Open: a destination with objects that has changes, or no file, would lose work.
    private void RequireCanReplaceDestination(bool discardUnsavedChanges)
    {
        if (discardUnsavedChanges || _tool.DestinationWad is not { WadIsEmpty: false } wad)
            return;

        if (_tool.HasUnsavedChanges || string.IsNullOrEmpty(wad.FileName))
            throw new InvalidOperationException("The destination wad has unsaved changes. Save it with wad.save first, or run the command again with discardUnsavedChanges after the user agreed to lose them.");
    }
}
