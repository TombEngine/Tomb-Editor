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

        bool switched = EditorActions.AutoswitchGameVersion(settings);

        Assert.IsFalse(switched);
        Assert.AreEqual(TRVersion.Game.TombEngine, settings.GameVersion);
        Assert.IsFalse(events.OfType<Editor.MessageEvent>().Any());
    }

    [TestMethod]
    public void NoWadsInTheSettingsAndAnEmptyListPassedChangesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;

        Assert.IsFalse(EditorActions.AutoswitchGameVersion(settings, []));
        Assert.AreEqual(TRVersion.Game.TombEngine, settings.GameVersion);
    }

    [TestMethod]
    public void WadOfAnotherGameVersionInTheSettingsSwitchesTheVersion()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;

        settings.Wads.Add(CreateWad(TRVersion.Game.TR3));

        Assert.IsTrue(EditorActions.AutoswitchGameVersion(settings));
        Assert.AreEqual(TRVersion.Game.TR3, settings.GameVersion);
    }

    [TestMethod]
    public void IncomingWadOfAnotherGameVersionSwitchesTheVersion()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;
        var incoming = new Wad2 { GameVersion = TRVersion.Game.TR2 };

        Assert.IsTrue(EditorActions.AutoswitchGameVersion(settings, [incoming]));
        Assert.AreEqual(TRVersion.Game.TR2, settings.GameVersion);
    }

    [TestMethod]
    public void WadOfTheSameGameVersionChangesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
        var settings = editor.Level.Settings;

        settings.Wads.Add(CreateWad(TRVersion.Game.TombEngine));

        Assert.IsFalse(EditorActions.AutoswitchGameVersion(settings));
        Assert.AreEqual(TRVersion.Game.TombEngine, settings.GameVersion);
    }

    // A wad that holds no data, like the ones of the resource undo tests, so that no file is needed.
    private static ReferencedWad CreateWad(TRVersion.Game version)
    {
        var wad = new ReferencedWad();

        typeof(ReferencedWad).GetProperty(nameof(ReferencedWad.Wad))!.SetValue(wad, new Wad2 { GameVersion = version });
        return wad;
    }
}
