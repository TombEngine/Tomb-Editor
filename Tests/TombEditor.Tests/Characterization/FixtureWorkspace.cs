using TestSupport;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization;

/// <summary>Opens the level of <see cref="FixtureLevel"/> in a workspace, for the tests that run commands on it.</summary>
public static class FixtureWorkspace
{
    /// <summary>Opens a new fixture level, with no unsaved changes.</summary>
    /// <param name="kind">The game version of the fixture.</param>
    public static (Workspace Workspace, FixtureHandles Handles) Create(FixtureKind kind = FixtureKind.TombEngine)
    {
        (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel(kind);

        // The statistics of the level are computed on a background task that reads the level and sends a message whenever it finishes, the watcher of the level files reloads changed files, and the autosave
        // saves on a timer; each acts in the background and is a race with the test, so all three are off.
        var workspace = new Workspace(TestSettings.Quiet(), level);

        workspace.Document.MarkSaved();
        return (workspace, handles);
    }
}
