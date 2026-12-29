using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.IO;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Lighting.Fog;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Lighting;

/// <summary>When the fog of a level is read from the script of its game (<see cref="LevelFogReading"/>). Which fog a script gives is tested with the reader.</summary>
[TestClass]
public sealed class LevelFogReadingTests
{
    [TestMethod]
    public void NothingIsReadWhileTheFogIsOff_AndTheFirstSwitchReadsIt()
    {
        using var rig = new Rig();
        rig.WriteScript(end: 9);

        rig.Activate();
        Thread.Sleep(100);
        Assert.IsNull(rig.Reading.Fog);

        rig.Switch(ViewportSettings.ShowDistanceFog, true);
        rig.WaitForEnd(9);

        rig.WriteScript(end: 10);
        rig.Switch(ViewportSettings.ShowDistanceFog, false);
        rig.Switch(ViewportSettings.ShowFogBulbs, true);
        rig.WaitForEnd(10);
    }

    [TestMethod]
    public void AChangeOfTheScriptShowsWhenTheUserComesBack_AndTheSameFogIsNotAnnouncedAgain()
    {
        using var rig = new Rig();
        rig.WriteScript(end: 9);
        rig.Switch(ViewportSettings.ShowDistanceFog, true);
        rig.WaitForEnd(9);
        int announced = rig.Announced;

        rig.Activate();
        Thread.Sleep(100);
        Assert.AreEqual(announced, rig.Announced);

        rig.WriteScript(end: 11);
        rig.Activate();
        rig.WaitForEnd(11);
        Assert.AreEqual(announced + 1, rig.Announced);

        rig.DeleteScript();
        rig.Activate();
        rig.WaitFor(() => rig.Reading.Fog?.Source == LevelFogSource.NoScript);
    }

    [TestMethod]
    public void AnotherEngineAndAnotherLevelAreReadAtOnce()
    {
        using var rig = new Rig();
        rig.WriteScript(end: 9);
        rig.Switch(ViewportSettings.ShowDistanceFog, true);
        rig.WaitForEnd(9);

        rig.Level.Settings.GameVersion = TRVersion.Game.TR2;
        rig.Messenger.SendThroughSession(new GameVersionChangedMessage(), rig.Host.Current);
        rig.WaitFor(() => rig.Reading.Fog?.Source == LevelFogSource.NotScripted);

        ILevelFogReading closed = rig.Reading;
        rig.Open("other");
        Assert.AreNotSame(closed, rig.Reading);
        rig.WaitFor(() => rig.Reading.Fog?.Source == LevelFogSource.NoLevel);

        rig.Level.Settings.GameLevelFilePath = "$(GameDirectory)/data/first.tr2";
        rig.Messenger.SendThroughSession(new LevelSettingsAppliedMessage(rig.Level.Settings, rig.Level.Settings, LevelSettingsChanges.Between(rig.Level.Settings, rig.Level.Settings), []), rig.Host.Current);
        rig.WaitForEnd(9);
        Assert.AreEqual(LevelFogSource.NotScripted, closed.Fog?.Source);
    }

    [TestMethod]
    public void AnotherFileNameOfTheLevelIsReadAtOnce()
    {
        using var rig = new Rig();
        rig.WriteScript(end: 9);
        rig.Level.Settings.LevelFilePath = Path.Combine(Path.GetTempPath(), "old.prj2");
        rig.Level.Settings.GameLevelFilePath = "$(GameDirectory)/data/$(LevelName).tr2";
        rig.Switch(ViewportSettings.ShowDistanceFog, true);
        rig.WaitFor(() => rig.Reading.Fog?.Source == LevelFogSource.NoLevel);

        // Saving the level in another file does this.
        rig.Level.Settings.LevelFilePath = Path.Combine(Path.GetTempPath(), "first.prj2");
        rig.Messenger.SendThroughSession(new LevelFileNameChangedMessage(), rig.Host.Current);
        rig.WaitForEnd(9);
    }

    private sealed class Rig : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
        private readonly UiThread _uiThread = new();
        private readonly ServiceProvider _services;

        private int _announced;

        public Rig()
        {
            var services = new ServiceCollection();

            services.AddSingleton(_settingsHost.Settings);
            services.AddSingleton<IUiDispatcher>(_uiThread);
            _services = services.AddTombEditorMessenger().AddLevelSessionServices().AddTombEditorLevelFog()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            Messenger = _services.GetRequiredService<IMessenger>();
            Messenger.Register<Rig, LevelFogReadMessage>(this, static (rig, _) =>
            {
                Assert.IsTrue(rig._uiThread.CheckAccess());
                rig._announced++;
            });
            Open("first");
        }

        public ILevelSessionHost Host { get; }

        public IMessenger Messenger { get; }

        public int Announced => Volatile.Read(ref _announced);

        public Level Level
            => Host.Current!.Level;

        public ILevelFogReading Reading
            => Host.Current!.Services.GetRequiredService<ILevelFogReading>();

        public void Activate()
            => Messenger.SendThroughSession(new ShellActivatedMessage(), Host.Current);

        public void Open(string name)
        {
            Level level = Level.CreateSimpleLevel(TRVersion.Game.TR2X);
            level.Settings.GameDirectory = _folder.FullName;
            level.Settings.GameLevelFilePath = $"$(GameDirectory)/data/{name}.tr2";
            _ = Host.Open(level);
        }

        public void WriteScript(int end)
        {
            Directory.CreateDirectory(Path.Combine(_folder.FullName, "cfg"));
            File.WriteAllText(Path.Combine(_folder.FullName, "cfg", "gameflow.json5"), $$"""{"levels": [{"path": "first.tr2", "fog_end": {{end}}}]}""");
        }

        public void DeleteScript()
            => Directory.Delete(Path.Combine(_folder.FullName, "cfg"), true);

        public void Switch(SettingDescriptor<bool> setting, bool value)
            => _ = _settingsHost.Settings.SetAsync(setting, value).Result;

        public void WaitForEnd(float end)
            => WaitFor(() => Reading.Fog?.Range?.End == end);

        public void WaitFor(Func<bool> condition)
            => Assert.IsTrue(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(20)), $"The fog is {Reading.Fog}.");

        public void Dispose()
        {
            _services.Dispose();
            _uiThread.Dispose();
            _settingsHost.Dispose();
            _folder.Delete(true);
        }
    }
}
