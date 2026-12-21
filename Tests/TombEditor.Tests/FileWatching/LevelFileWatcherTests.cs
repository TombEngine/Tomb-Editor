using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.FileWatching;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.FileWatching;

/// <summary>
/// The watcher of the files of a level, a service of the level session: it watches while the settings ask for reloads and follows their switch, and it ends with its session.
/// </summary>
[TestClass]
public sealed class LevelFileWatcherTests
{
    [TestMethod]
    public void TheWatcherFollowsTheSwitchOfTheSettings_AndStartsWatchingAtOnceWhenTurnedOn()
    {
        using var rig = new Rig(reloadFiles: false);
        LevelFileWatcher watcher = rig.Watcher;

        Assert.IsFalse(watcher.IsWatching);

        _ = rig.Settings.SetAsync(GeneralSettings.ReloadFilesAutomaticallyWhenChanged, true).Result;

        Assert.IsTrue(watcher.IsWatching);

        _ = rig.Settings.SetAsync(GeneralSettings.ReloadFilesAutomaticallyWhenChanged, false).Result;

        Assert.IsFalse(watcher.IsWatching);
    }

    [TestMethod]
    public void EachLevelHasAWatcherOfItsOwn_AndTheWatcherOfAnEndedSessionStopsAndNoLongerFollowsTheSettings()
    {
        using var rig = new Rig(reloadFiles: true);
        LevelFileWatcher ended = rig.Watcher;

        _ = rig.Host.Open(Level.CreateSimpleLevel());

        LevelFileWatcher current = rig.Watcher;

        Assert.AreNotSame(ended, current);
        Assert.IsFalse(ended.IsWatching);
        Assert.IsTrue(current.IsWatching);

        _ = rig.Settings.SetAsync(GeneralSettings.ReloadFilesAutomaticallyWhenChanged, false).Result;
        _ = rig.Settings.SetAsync(GeneralSettings.ReloadFilesAutomaticallyWhenChanged, true).Result;

        Assert.IsFalse(ended.IsWatching);
        Assert.IsTrue(current.IsWatching);
    }

    // The watcher as the program registers it, in the session of a level of a container with scope validation.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;

        public Rig(bool reloadFiles)
        {
            _ = Settings.SetAsync(GeneralSettings.ReloadFilesAutomaticallyWhenChanged, reloadFiles).Result;

            var services = new ServiceCollection();

            services.AddSingleton(Settings);
            _services = services.AddTombEditorMessenger().AddLevelSessionServices().AddTombEditorLevelFileWatcher()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            _ = Host.Open(Level.CreateSimpleLevel());
        }

        public ISettings Settings { get; } = TestSettings.Create();

        public ILevelSessionHost Host { get; }

        public LevelFileWatcher Watcher
            => Host.Current!.Services.GetRequiredService<LevelFileWatcher>();

        public void Dispose()
            => _services.Dispose();
    }
}
