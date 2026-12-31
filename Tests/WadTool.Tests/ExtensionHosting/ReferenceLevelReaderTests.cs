using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Services;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// What an extension reads of the reference level.
/// </summary>
[TestClass]
public sealed class ReferenceLevelReaderTests
{
    private readonly string _folder = Directory.CreateTempSubdirectory("wad-reference-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public async Task TheLevelIsLoadedByItsPath_AndTellsItsSlots()
    {
        using var scope = new ToolScope();
        using ReferenceLevelReader reference = ActivatorUtilities.CreateInstance<ReferenceLevelReader>(scope.Services, scope.CreateFileRuns(), scope.CreateNotices());
        string file = Path.Combine(_folder, "Level.prj2");
        int notices = 0;

        reference.Changed += _ =>
        {
            notices++;

            return Task.CompletedTask;
        };

        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.ExistingRooms.First();

        room.AddObject(level, new StaticInstance { WadObjectId = new WadStaticId(7) });
        room.AddObject(level, new MoveableInstance { WadObjectId = new WadMoveableId(3) });
        room.AddObject(level, new StaticInstance { WadObjectId = new WadStaticId(7) });
        room.AddObject(level, new LightInstance(LightType.Point));
        level.Settings.LevelFilePath = file;
        Prj2Writer.SaveToPrj2(file, level);

        Assert.IsNull(await reference.ReadAsync());
        Assert.AreEqual(OutcomeKind.Unchanged, (await reference.UnloadAsync()).Kind);
        Assert.AreEqual(OutcomeKind.Done, (await reference.LoadAsync(file)).Kind);

        ReferenceLevel read = (await reference.ReadAsync())!;

        Assert.AreEqual((file, "TR4", 0), (read.FileName, read.Engine, read.Sounds.Count));
        CollectionAssert.AreEqual(
            new[] { new ReferenceObject(new WadSlot(WadObjectKind.Moveable, 3), 1), new ReferenceObject(new WadSlot(WadObjectKind.Static, 7), 2) }, read.Objects.ToArray());

        Assert.AreEqual(RefusalKind.Failed, (await reference.LoadAsync(Path.Combine(_folder, "Missing.prj2"))).Refusal);
        Assert.IsNotNull(await reference.ReadAsync());
        Assert.AreEqual(1, notices);
        Assert.AreEqual(OutcomeKind.Done, (await reference.UnloadAsync()).Kind);
        Assert.IsNull(await reference.ReadAsync());
        Assert.AreEqual(2, notices);
    }

    [TestMethod]
    public async Task TheSoundsOfTheCatalogsAreRead_WithTheOnesOfTheLevel()
    {
        using var scope = new ToolScope();
        using ReferenceLevelReader reference = ActivatorUtilities.CreateInstance<ReferenceLevelReader>(scope.Services, scope.CreateFileRuns(), scope.CreateNotices());
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        string file = Path.Combine(_folder, "Sounds.xml");
        string missing = Path.Combine(_folder, "Missing.xml");
        var sounds = new WadSounds();

        sounds.SoundInfos.Add(new WadSoundInfo(9) { Name = "SPLASH" });
        sounds.SoundInfos.Add(new WadSoundInfo(4) { Name = "STEP", Samples = { new WadSample("step.wav") } });
        WadSounds.SaveToXml(file, sounds);
        level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(level.Settings, file));
        level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(level.Settings, missing));
        level.Settings.SelectedSounds.Add(4);
        level.Settings.SelectedSounds.Add(7);
        scope.Services.GetRequiredService<ReferenceLevelService>().Replace(level);

        ReferenceLevel read = (await reference.ReadAsync())!;

        CollectionAssert.AreEqual(
            new[] { new ReferenceSound(4, "STEP") { IsIncluded = true, SampleCount = 1, Catalog = file }, new ReferenceSound(9, "SPLASH") { Catalog = file } }, read.Sounds.ToArray());

        CollectionAssert.AreEqual(
            new[] { new ReferenceSound(7, TrCatalog.GetOriginalSoundName(TRVersion.Game.TR4, 7)) { IsIncluded = true } }, read.MissingSounds.ToArray());

        CollectionAssert.AreEqual(new[] { (file, 2, false), (missing, 0, true) }, read.Catalogs.Select(static catalog => (catalog.File, catalog.SoundCount, catalog.Problem is not null)).ToArray());
        StringAssert.Contains(read.Catalogs[1].Problem, missing);
    }
}
