using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.FileWatching;
using TombEditor.LevelFiles;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The start of the program before its window (<see cref="EditorStart"/>), and what the program shows about the file of the open level (<see cref="OpenLevelFile"/>).
/// </summary>
[TestClass]
public sealed class EditorStartTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheSettingsAreAppliedBeforeTheLevelOpens_AndItsRoomGetsTheWallGridThatTheSettingsAskFor(bool grid)
    {
        using var rig = new Rig(TestSettings.With(GeneralSettings.GridNewRoom, grid));
        var log = new List<string>();
        var messenger = rig.Provider.GetRequiredService<IMessenger>();
        var sessions = rig.Provider.GetRequiredService<ILevelSessionHost>();

        messenger.Register<List<string>, SettingsAppliedMessage>(log, (entries, message) => entries.Add($"settings, keys {message.UpdateKeyboardShortcuts}, level open {sessions.Current is not null}"));
        messenger.Register<List<string>, LevelOpenedMessage>(log, static (entries, _) => entries.Add("level"));

        Level level = rig.Start();

        CollectionAssert.AreEqual(new[] { "settings, keys True, level open False", "level" }, log);
        Assert.AreSame(level, sessions.Current?.Level);
        Assert.AreEqual(grid, level.Rooms[0].Sectors[0, 5].Floor.Max > 0);
    }

    [TestMethod]
    public void TheStopEndsTheWatcherOfTheLevelFiles()
    {
        using var rig = new Rig(TestSettings.With(GeneralSettings.ReloadFilesAutomaticallyWhenChanged, true));

        _ = rig.Start();

        LevelFileWatcher watcher = rig.Provider.GetRequiredService<ICurrent<LevelFileWatcher>>().Value;

        Assert.IsTrue(watcher.IsWatching);

        rig.Provider.GetRequiredService<EditorStart>().Stop();

        Assert.IsFalse(watcher.IsWatching);
    }

    [TestMethod]
    public void TheFileOfTheOpenLevelIsShownAtOnce_AndAgainAfterASaveUnderAnotherNameAndForTheNextLevel()
    {
        using var rig = new Rig(TestSettings.Create());
        var shown = new List<string?>();
        Level first = rig.Start();

        rig.Provider.GetRequiredService<EditorStart>().ShowOpenFile(shown.Add);

        first.Settings.LevelFilePath = "first.prj2";
        rig.Provider.GetRequiredService<ICurrent<ILevelDocument>>().Value.AnnounceFileName();

        Level second = Level.CreateSimpleLevel();

        second.Settings.LevelFilePath = "second.prj2";
        _ = rig.Provider.GetRequiredService<ILevelOpener>().Open(second);

        Assert.IsTrue(string.IsNullOrEmpty(shown[0]), "A new level has no file.");
        Assert.AreEqual("first.prj2", shown[1]);
        Assert.AreEqual(2, shown.TakeWhile(static path => path != "second.prj2").Count(), "The name of the first level is not shown for the second one.");
        Assert.IsTrue(shown.Skip(2).All(static path => path == "second.prj2"));
    }

    [TestMethod]
    public void TheHostOfTheExtensionsIsMadeWithTheNodeCatalogs_AndNotBefore()
    {
        using var rig = new Rig(TestSettings.Create());

        _ = rig.Start();

        Assert.IsFalse(rig.HasExtensionHost);
        rig.Provider.GetRequiredService<EditorStart>().AddNodeCatalogs(extensionsRun: true);
        Assert.IsTrue(rig.HasExtensionHost);
    }

    private sealed class Rig : IDisposable
    {
        public Rig(ISettings settings)
        {
            var services = new ServiceCollection();

            services.AddSingleton(settings);
            services.AddSingleton(provider =>
            {
                HasExtensionHost = true;
                return ActivatorUtilities.CreateInstance<ExtensionHost>(provider);
            });
            services.AddLocatedDialogServices().AddTombEditorState();
            Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        }

        public ServiceProvider Provider { get; }

        public bool HasExtensionHost { get; private set; }

        public Level Start()
        {
            Level level = Level.CreateSimpleLevel();

            Provider.GetRequiredService<EditorStart>().Start(new ImmediateSynchronizationContext(), level);

            return level;
        }

        public void Dispose()
            => Provider.Dispose();
    }
}
