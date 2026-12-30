#nullable enable

using System;
using System.IO;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Files;
using WadTool.Documents;
using WadTool.Sessions;
using WadTool.Settings;

namespace WadTool.Operations;

/// <summary>
/// Creates, opens and saves wads without a dialog: the steps that New, Open and Save of the main window take after they have asked. What the window asks (the unsaved changes, the file)
/// is decided before; the operations never ask.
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
    /// <exception cref="ArgumentException">The game version is not one that a new wad can have.</exception>
    public void CreateNew(TRVersion.Game gameVersion)
    {
        if (!TRVersion.NativeVersions.Contains(gameVersion))
            throw new ArgumentException("A new wad is for one of " + string.Join(", ", TRVersion.NativeVersions) + ", not " + gameVersion + ".");

        if (Replace(WadArea.Destination, new Wad2 { GameVersion = gameVersion }) is { } session)
            WadDocumentState.Of(session).MarkSaved();
    }

    /// <summary>Makes a new empty destination wad that stays marked unsaved, so the title shows it and closing asks about it: the wad that the program starts with when the options ask for one.</summary>
    /// <param name="gameVersion">The game version.</param>
    public void CreateUntitled(TRVersion.Game gameVersion)
        => Replace(WadArea.Destination, new Wad2 { GameVersion = gameVersion });

    /// <summary>Tells whether a path leads to the file of a wad.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="path">The path.</param>
    /// <returns><see langword="false"/> also for a wad that has no file.</returns>
    internal static bool IsOwnFile(Wad2 wad, string path)
        => FilePaths.AreSameFile(path, OwnFile(wad));

    /// <summary>Tells whether a save would replace what something else wrote to the file of a wad since the wad was opened from it or saved to it.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="path">The file that the save would write.</param>
    /// <returns><see langword="true"/> when the file is the one of the wad and has changed; <see langword="false"/> for another file, and for a file that is gone.</returns>
    internal static bool IsOwnFileChanged(Wad2 wad, string path)
        => IsOwnFile(wad, path) && DiskFileStamp.IsChanged(path, wad.KnownFile);

    /// <summary>
    /// Writes a wad to a wad2 file: the save of Save, Save As and the conversion of the window, after the path is known. A wad that had no file is read back from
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

        if (_workspace.Destination is { } destination)
            WadDocumentState.Of(destination).NotifySaved();

        if (!FilePaths.AreSameFile(path, ownFile))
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
}
