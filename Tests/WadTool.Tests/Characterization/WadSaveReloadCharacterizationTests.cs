using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using TestSupport;
using TombLib.LevelData.IO;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Characterization;

/// <summary>
/// Saves wads with the Wad2 writer and loads them again with the Wad2 loader. The round trip must be lossless for every field that
/// <see cref="WadTextDump"/> prints. Fields that the dump leaves out because they legitimately change on save: the file name (the loader sets
/// the path it read), the time stamp (the writer stores the stamp of the wad; the dump never prints it), the path of a texture image (a
/// texture reloads from its pixels, so its file name is empty) and the sound catalog path of a sound (set by the loader).
/// </summary>
[TestClass]
public class WadSaveReloadCharacterizationTests
{
    private static ToolScope Begin(bool withSource = false)
    {
        var scope = new ToolScope { Destination = WadFixture.Create() };

        if (withSource)
            scope.Source = WadFixture.CreateSource();

        return scope;
    }

    [TestMethod]
    public void Fixture_RoundTripIsLossless()
        => AssertRoundTrip(WadFixture.Create());

    [TestMethod]
    public void Fixture_RoundTripIsStableAfterASecondSave()
    {
        var once = SaveAndReload(WadFixture.Create());
        AssertRoundTrip(once);
    }

    [TestMethod]
    public void Source_RoundTripIsLossless()
        => AssertRoundTrip(WadFixture.CreateSource());

    [TestMethod]
    public void AfterCopyObject_RoundTripIsLossless()
    {
        using var scope = Begin(withSource: true);

        WadActions.CopyObject(scope.Tool, scope.Configuration, scope.Notifications,
            [new WadMoveableId(WadFixture.SourceMoveableId), new WadStaticId(WadFixture.SourceStaticId), new WadSpriteSequenceId(WadFixture.SourceSpriteSequenceId)],
            alwaysChooseId: false, dialogs: new TestWadToolDialogs(), beforeChange: static () => { });

        AssertRoundTrip(scope.Destination);
    }

    [TestMethod]
    public void AfterConsolidateTextures_RoundTripIsLossless()
    {
        using var scope = Begin();

        scope.Shell.ConsolidateTextures([new WadMoveableId(35), new WadMoveableId(37), new WadStaticId(5)]);

        AssertRoundTrip(scope.Destination);
    }

    [TestMethod]
    public void AfterAnimationEditorSave_RoundTripIsLossless()
    {
        using var scope = Begin();
        var editor = new AnimationEditor(scope.Tool, scope.Configuration, scope.Notifications, scope.Destination, new WadMoveableId(35));
        editor.SaveChanges(null);

        AssertRoundTrip(scope.Destination);
    }

    [TestMethod]
    public void AfterTombEngineConversion_RoundTripIsLossless()
    {
        using var scope = Begin();
        var converted = WadEngineConversion.ToTombEngine(scope.Destination, TombEngineConverter.ReferenceWadPath);

        AssertRoundTrip(converted);
    }

    [TestMethod]
    public void AfterDeleteAndChangeSlot_RoundTripIsLossless()
    {
        var wad = WadFixture.Create();
        wad.Remove(new WadMoveableId(37));
        wad.AssignNewId(new WadStaticId(5), new WadStaticId(25));

        AssertRoundTrip(wad);
    }

    [TestMethod]
    public void SavedFile_SoundsAreWrittenNextToTheWad()
    {
        string folder = NewFolder();

        try
        {
            string path = Path.Combine(folder, "fixture.wad2");
            Wad2Writer.SaveToFile(WadFixture.Create(), path);

            Assert.IsTrue(File.Exists(path));
            Assert.IsTrue(File.Exists(Path.Combine(folder, "fixture.xml")), "The sounds are saved as an XML file next to the wad2.");
            Assert.IsFalse(File.Exists(path + ".tmp"), "The temporary file of the safe save is gone.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static void AssertRoundTrip(Wad2 wad)
    {
        string before = WadTextDump.Dump(wad);
        string after = WadTextDump.Dump(SaveAndReload(wad));

        Assert.AreEqual(before, after);
    }

    private static Wad2 SaveAndReload(Wad2 wad)
    {
        string folder = NewFolder();

        try
        {
            string path = Path.Combine(folder, "roundtrip.wad2");
            Wad2Writer.SaveToFile(wad, path);

            return Wad2Loader.LoadFromFile(path, withSounds: true);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string NewFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "WadToolCharacterization-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }
}
