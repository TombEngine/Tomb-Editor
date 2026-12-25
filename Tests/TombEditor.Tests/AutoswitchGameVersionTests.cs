using TestSupport;
using TombEditor.LevelResources;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests;

[TestClass]
[DoNotParallelize]
public class AutoswitchGameVersionTests
{
    [TestMethod]
    public void NoWadsInTheSettingsAndNoWadsPassedChangesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;
        var events = new EditorEventLog();

        editor.EditorEventRaised += events.Add;

        bool switched = editor.Service<LevelWadFiles>().MatchGameVersion(settings);

        Assert.IsFalse(switched);
        Assert.AreEqual(TRVersion.Game.TombEngine, settings.GameVersion);
        Assert.IsFalse(events.OfType<Editor.MessageEvent>().Any());
    }

    [TestMethod]
    public void NoWadsInTheSettingsAndAnEmptyListPassedChangesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;

        Assert.IsFalse(editor.Service<LevelWadFiles>().MatchGameVersion(settings, []));
        Assert.AreEqual(TRVersion.Game.TombEngine, settings.GameVersion);
    }

    [TestMethod]
    public void WadOfAnotherGameVersionInTheSettingsSwitchesTheVersion()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;

        settings.Wads.Add(CreateWad(TRVersion.Game.TR3));

        Assert.IsTrue(editor.Service<LevelWadFiles>().MatchGameVersion(settings));
        Assert.AreEqual(TRVersion.Game.TR3, settings.GameVersion);
    }

    [TestMethod]
    public void IncomingWadOfAnotherGameVersionSwitchesTheVersion()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;
        var incoming = new Wad2 { GameVersion = TRVersion.Game.TR2 };

        Assert.IsTrue(editor.Service<LevelWadFiles>().MatchGameVersion(settings, [incoming]));
        Assert.AreEqual(TRVersion.Game.TR2, settings.GameVersion);
    }

    [TestMethod]
    public void WadOfTheSameGameVersionChangesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;

        settings.Wads.Add(CreateWad(TRVersion.Game.TombEngine));

        Assert.IsFalse(editor.Service<LevelWadFiles>().MatchGameVersion(settings));
        Assert.AreEqual(TRVersion.Game.TombEngine, settings.GameVersion);
    }

    [TestMethod]
    [DataRow(19)]
    [DataRow(0)]
    [DataRow(-1)]
    public void WadOfANumberThatNamesNoEngineChangesNothing(int number)
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;
        string output = settings.GameLevelFilePath;

        settings.Wads.Add(CreateWad((TRVersion.Game)number));

        Assert.IsFalse(editor.Service<LevelWadFiles>().MatchGameVersion(settings));
        Assert.AreEqual(TRVersion.Game.TombEngine, settings.GameVersion);
        Assert.AreEqual(output, settings.GameLevelFilePath);
    }

    private static ReferencedWad CreateWad(TRVersion.Game version)
        => InMemoryWad.Create(new Wad2 { GameVersion = version });
}
