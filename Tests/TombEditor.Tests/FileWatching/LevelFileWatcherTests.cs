using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.FileWatching;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.FileWatching;

/// <summary>
/// The watcher of the files of a level, a service of the level session: it watches while the settings ask for reloads and follows their switch, and it ends with its session.
/// A file that changes is loaded again, whatever other files change with it and whatever the UI thread does meanwhile.
/// </summary>
[TestClass]
public sealed class LevelFileWatcherTests
{
    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(20);

    // Only a model that was loaded again asks the watcher to follow the files of the level again: it may name other textures now.
    private static readonly LoadedTexturesChangedMessage s_texturesReloaded = new(TextureToSelect: null, WatchFiles: false);
    private static readonly LoadedImportedGeometriesChangedMessage s_modelsReloaded = new(WatchFiles: true);

    // The watcher compares the folders in lower case.
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "te-watcher-" + Guid.NewGuid().ToString("N"));

    [TestInitialize]
    public void CreateFolder()
        => Directory.CreateDirectory(_folder);

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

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

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ATextureAndAWadThatChangeTogetherAreBothLoadedAgain(bool textureFirst)
    {
        using var uiThread = new DedicatedThreadDispatcher("LevelFileWatcherTests");
        Level level = Level.CreateSimpleLevel();
        LevelTexture texture = AddTexture(level);
        ReferencedWad wad = AddWad(level);

        using var rig = new Rig(reloadFiles: true, level, uiThread);

        if (textureFirst)
        {
            WriteTexture(128);
            WriteWad(TRVersion.Game.TR5);
        }
        else
        {
            WriteWad(TRVersion.Game.TR5);
            WriteTexture(128);
        }

        WaitFor(() => texture.Image.Width == 128, "The texture is loaded again.");
        WaitFor(() => wad.Wad?.GameVersion == TRVersion.Game.TR5, "The wad is loaded again.");
        WaitFor(() => rig.Reloaded.Contains(s_texturesReloaded) && rig.Reloaded.Contains(new LoadedWadsChangedMessage(WatchFiles: false)), "Both reloads are announced.");
    }

    [TestMethod]
    public void AModelThatChangesWhileACommandReplacesTheListOfFiles_IsLoadedAgainAfterTheCommand()
    {
        using var uiThread = new DedicatedThreadDispatcher("LevelFileWatcherTests");
        Level level = Level.CreateSimpleLevel();
        ImportedGeometry model = AddModel(level);

        using var rig = new Rig(reloadFiles: true, level, uiThread);

        Task command = uiThread.InvokeAsync(() =>
        {
            WriteModel(height: 300);
            Thread.Sleep(1000);
            rig.Announce(new LevelSettingsAppliedMessage(level.Settings, level.Settings, LevelSettingsChanges.Between(level.Settings, level.Settings), []));
        });

        Assert.IsTrue(command.Wait(s_limit), "The UI thread does not wait for a watcher that waits for the UI thread.");
        WaitFor(() => model.LoadedModel?.BoundingBox.Maximum.Y == 300.0f, "The model is loaded again.");
        WaitFor(() => rig.Reloaded.Contains(s_modelsReloaded), "The reload is announced.");
    }

    [TestMethod]
    public void AModelIsLoadedBeforeItsChangeIsAnnounced()
    {
        using var uiThread = new DedicatedThreadDispatcher("LevelFileWatcherTests");
        Level level = Level.CreateSimpleLevel();
        ImportedGeometry model = AddModel(level);
        float? announced = null;

        using var rig = new Rig(reloadFiles: true, level, uiThread, () => announced ??= model.LoadedModel?.BoundingBox.Maximum.Y);

        WriteModel(height: 300);

        WaitFor(() => rig.Reloaded.Contains(s_modelsReloaded), "The reload is announced.");
        Assert.AreEqual(300.0f, announced);
        Assert.IsTrue(rig.Document.HasUnsavedChanges, "A reloaded file is a change of the level.");
    }

    [TestMethod]
    public void AReloadThatArrivesAfterTheLevelWasClosedIsDropped()
    {
        using var uiThread = new DedicatedThreadDispatcher("LevelFileWatcherTests");
        Level level = Level.CreateSimpleLevel();
        ImportedGeometry model = AddModel(level);
        LevelTexture texture = AddTexture(level);

        using var rig = new Rig(reloadFiles: true, level, uiThread);

        uiThread.Invoke(() =>
        {
            WriteModel(height: 300);
            WriteTexture(128);
            Thread.Sleep(1000);
            _ = rig.Host.Open(Level.CreateSimpleLevel());
        });

        // Whatever the watcher posted before the level was closed has run after this call.
        uiThread.Invoke(static () => { });

        Assert.AreEqual(100.0f, model.LoadedModel?.BoundingBox.Maximum.Y);
        Assert.AreEqual(64, texture.Image.Width);
        Assert.IsTrue(rig.Reloaded.IsEmpty);
    }

    [TestMethod]
    public void AReloadedTextureKeepsTheFootstepSoundsAndTheFileThatWereSetMeanwhile()
    {
        using var uiThread = new DedicatedThreadDispatcher("LevelFileWatcherTests");
        Level level = Level.CreateSimpleLevel();
        LevelTexture texture = AddTexture(level);

        using var rig = new Rig(reloadFiles: true, level, uiThread);

        uiThread.Invoke(() =>
        {
            WriteTexture(128);
            Thread.Sleep(1000);
            texture.SetFootStepSound(0, 0, TextureFootStep.Type.Ice);
        });

        WaitFor(() => texture.Image.Width == 128, "The texture is loaded again.");
        Assert.AreEqual(TextureFootStep.Type.Ice, texture.GetFootStepSound(0, 0));
        Assert.AreEqual(2, texture.FootStepSoundWidth, "The grid of the sounds follows the new picture.");
    }

    [TestMethod]
    public void ATextureThatWasDeletedShowsAsMissing()
    {
        using var uiThread = new DedicatedThreadDispatcher("LevelFileWatcherTests");
        Level level = Level.CreateSimpleLevel();
        LevelTexture texture = AddTexture(level);

        using var rig = new Rig(reloadFiles: true, level, uiThread);

        File.Delete(TextureFile);

        WaitFor(() => texture.LoadException is not null, "The texture is missing.");
        WaitFor(() => rig.Reloaded.Contains(s_texturesReloaded), "The change is announced.");
    }

    private string TextureFile => Path.Combine(_folder, "texture.png");

    private string WadFile => Path.Combine(_folder, "objects.wad2");

    private string ModelFile => Path.Combine(_folder, "model.obj");

    private static void WaitFor(Func<bool> condition, string message)
    {
        var watch = Stopwatch.StartNew();

        while (!condition())
        {
            if (watch.Elapsed > s_limit)
                Assert.Fail(message);

            Thread.Sleep(20);
        }
    }

    private void WriteTexture(int width)
        => ImageC.CreateNew(width, 64).SaveToFile(TextureFile);

    private void WriteWad(TRVersion.Game gameVersion)
        => Wad2Writer.SaveToFile(new Wad2 { GameVersion = gameVersion }, WadFile);

    private void WriteModel(int height)
        => File.WriteAllText(ModelFile, $"""
            mtllib model.mtl
            o Sheet
            usemtl Paper
            v 0 0 0
            v 100 0 0
            v 0 {height} 0
            vt 0 0
            vt 1 0
            vt 0 1
            f 1/1 2/2 3/3
            """);

    private LevelTexture AddTexture(Level level)
    {
        WriteTexture(64);

        var texture = new LevelTexture(level.Settings, TextureFile);

        Assert.IsNull(texture.LoadException);
        level.Settings.Textures.Add(texture);

        return texture;
    }

    private ReferencedWad AddWad(Level level)
    {
        WriteWad(TRVersion.Game.TR4);

        var wad = new ReferencedWad(level.Settings, WadFile);

        Assert.IsNull(wad.LoadException);
        level.Settings.Wads.Add(wad);

        return wad;
    }

    private ImportedGeometry AddModel(Level level)
    {
        ImageC.CreateNew(4, 4).SaveToFile(Path.Combine(_folder, "paper.png"));
        File.WriteAllText(Path.Combine(_folder, "model.mtl"), "newmtl Paper\nmap_Kd paper.png\n");
        WriteModel(height: 100);

        var model = new ImportedGeometry();

        level.Settings.ImportedGeometryUpdate(model, ImportedGeometryInfo.Default with { Path = ModelFile });
        Assert.AreEqual(100.0f, model.LoadedModel?.BoundingBox.Maximum.Y, model.LoadException?.Message);
        level.Settings.ImportedGeometries.Add(model);

        return model;
    }

    // The watcher as the program registers it, in the session of a level of a container with scope validation.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;
        private readonly IMessenger _messenger;

        public Rig(bool reloadFiles, Level? level = null, IUiDispatcher? uiThread = null, Action? onReloaded = null)
        {
            _ = Settings.SetAsync(GeneralSettings.ReloadFilesAutomaticallyWhenChanged, reloadFiles).Result;

            var services = new ServiceCollection();

            services.AddSingleton(Settings);

            if (uiThread is not null)
                services.AddSingleton(uiThread);

            _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport()
                .AddTombEditorLighting().AddTombEditorDocuments().AddTombEditorLevelFileWatcher()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            _messenger = _services.GetRequiredService<IMessenger>();
            Record<LoadedTexturesChangedMessage>(onReloaded);
            Record<LoadedWadsChangedMessage>(onReloaded);
            Record<LoadedImportedGeometriesChangedMessage>(onReloaded);

            _ = Host.Open(level ?? Level.CreateSimpleLevel());
            _ = Watcher;
        }

        public ISettings Settings { get; } = TestSettings.Create();

        public ILevelSessionHost Host { get; }

        // The messages of the lists whose files were loaded again.
        public ConcurrentQueue<object> Reloaded { get; } = new();

        public LevelFileWatcher Watcher
            => Host.Current!.Services.GetRequiredService<LevelFileWatcher>();

        public void Announce(LevelSettingsAppliedMessage message)
            => _messenger.SendThroughSession(message, Host.Current);

        public ILevelDocument Document
            => Host.Current!.Services.GetRequiredService<ILevelDocument>();

        public void Dispose()
            => _services.Dispose();

        private void Record<TMessage>(Action? onReloaded) where TMessage : class
        {
            _messenger.Register<Rig, TMessage>(this, (_, message) =>
            {
                onReloaded?.Invoke();
                Reloaded.Enqueue(message);
            });
        }
    }
}
