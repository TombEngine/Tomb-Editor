#nullable enable

using System;
using System.Threading;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.ExtensionHosting;
using TombEditor.FileWatching;
using TombEditor.LevelFiles;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Composition;

/// <summary>Brings the services to the state in which the first view can be made, and stops the ones that must be still before the services end.</summary>
/// <param name="messages">The messages to the views, which run on the UI thread.</param>
/// <param name="settings">The settings.</param>
/// <param name="settingsAnnouncer">Announces the settings, from which the mode service takes the tool of the mode.</param>
/// <param name="opener">Opens the first level.</param>
/// <param name="newRooms">Lays the wall grid in the room of a new level.</param>
/// <param name="files">The watcher of the files of the open level.</param>
/// <param name="openFile">Tells which level file is open.</param>
/// <param name="nodeCatalogs">Gives what adds the node catalogs of the extensions. It needs the host of the extensions, which is made only then.</param>
internal sealed class EditorStart(
    ViewMessages messages,
    ISettings settings,
    ISettingsAnnouncer settingsAnnouncer,
    ILevelOpener opener,
    ICurrent<NewRooms> newRooms,
    ICurrent<LevelFileWatcher> files,
    OpenLevelFile openFile,
    Func<ExtensionNodeCatalogs> nodeCatalogs)
{
    /// <summary>Applies the settings and opens a first level, so a view finds a level from its start on. Call it on the UI thread.</summary>
    /// <param name="thread">The UI thread.</param>
    /// <param name="level">The level.</param>
    public void Start(SynchronizationContext thread, Level level)
    {
        messages.RunOn(thread);
        settingsAnnouncer.AnnounceApplied(updateKeyboardShortcuts: true);
        _ = opener.Open(level);

        // Make border wall grids, as in dxtre3d
        if (settings.Get(GeneralSettings.GridNewRoom))
            newRooms.Value.GridWalls(level.Rooms[0], level.Rooms[0].LocalArea);
    }

    /// <summary>Has the settings applied again after another program changed their files.</summary>
    /// <param name="settingsFiles">The watcher of the settings files.</param>
    public void Follow(SettingsFileWatcher settingsFiles)
        => settingsFiles.Attach(settingsAnnouncer);

    /// <summary>Shows the file of the open level now, and again after each change of it.</summary>
    /// <param name="show">Takes the full path of the file, which is <see langword="null"/> or empty for a level that was never saved.</param>
    public void ShowOpenFile(Action<string?> show)
        => openFile.Follow(show);

    /// <summary>Adds the node catalogs of the extensions, once those that run have started.</summary>
    /// <param name="extensionsRun">Whether the extensions run. A batch build runs none, and the game still needs the node scripts of those that are turned on.</param>
    public void AddNodeCatalogs(bool extensionsRun)
    {
        if (extensionsRun)
            nodeCatalogs().AddRunning();
        else
            nodeCatalogs().AddTurnedOn();
    }

    /// <summary>Stops the watcher of the files of the open level, which reloads a file that changes.</summary>
    public void Stop()
        => files.Value.Dispose();
}
