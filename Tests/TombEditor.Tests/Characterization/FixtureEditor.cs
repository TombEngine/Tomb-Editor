using TestSupport;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization;

/// <summary>Creates an editor over the level of <see cref="FixtureLevel"/>, for the tests that run commands on it.</summary>
/// <remarks>
/// The <c>Editor</c> constructor watches the default configuration file next to TombLib.dll and may create the <c>Configs</c> folder of the test output;
/// that is not seamed without a change to the product, and <c>Dispose</c> stops the watcher.
/// </remarks>
public static class FixtureEditor
{
    /// <summary>Creates an editor over a new fixture level, with no unsaved changes.</summary>
    /// <param name="kind">The game version of the fixture.</param>
    public static (Editor Editor, FixtureHandles Handles) Create(FixtureKind kind = FixtureKind.TombEngine)
    {
        (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel(kind);

        // The statistics of the level are computed on a background task that reads the level and raises an event whenever it finishes, the watcher of the level
        // files reloads changed files, and the autosave saves on a timer; each acts in the background and is a race with
        // the test, so all three are off (configuration options, no product change).
        var configuration = new Configuration();

        configuration.Window_Layout.ShowStats = false;
        configuration.Editor_ReloadFilesAutomaticallyWhenChanged = false;
        configuration.AutoSave_Enable = false;

        var editor = new Editor(new ImmediateSynchronizationContext(), configuration, TestSettings.Quiet(), level)
        {
            HasUnsavedChanges = false
        };

        return (editor, handles);
    }
}

/// <summary>A synchronization context that runs a callback at once on the calling thread.</summary>
internal sealed class ImmediateSynchronizationContext : SynchronizationContext
{
    public override void Send(SendOrPostCallback callback, object? state)
        => callback(state);
}
