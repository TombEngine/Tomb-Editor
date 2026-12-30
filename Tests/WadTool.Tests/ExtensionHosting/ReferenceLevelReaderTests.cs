using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;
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
        var sounds = new WadSounds();

        sounds.SoundInfos.Add(new WadSoundInfo(9) { Name = "SPLASH" });
        sounds.SoundInfos.Add(new WadSoundInfo(4) { Name = "STEP", Samples = { new WadSample("step.wav") } });
        WadSounds.SaveToXml(file, sounds);
        level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(level.Settings, file));
        level.Settings.SelectedSounds.Add(4);
        scope.Services.GetRequiredService<ReferenceLevelService>().Replace(level);

        CollectionAssert.AreEqual(
            new[] { new ReferenceSound(4, "STEP") { IsIncluded = true, SampleCount = 1 }, new ReferenceSound(9, "SPLASH") }, (await reference.ReadAsync())!.Sounds.ToArray());
    }
}
