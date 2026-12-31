using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Wad.Tr4Wad;
using TombLib.Wad.TrLevels;

namespace TombLib.Data.Tests.Wad;

/// <summary>What the loaders of old wads and levels leave out or repair stays with the wad.</summary>
[TestClass]
public sealed class WadLoadNotesTests
{
    [TestMethod]
    public void ObjectsWithTheSlotOfAnother_AreTold_WhetherTheirNameHelpsOrNot()
    {
        CatalogSetup.EnsureLoaded();

        const uint moveableSlot = 34, staticSlot = 7;

        Tr4Wad old = CreateTr4Wad();
        string moveable = TrCatalog.GetMoveableName(TRVersion.Game.TR4, moveableSlot);
        string wadStatic = TrCatalog.GetStaticName(TRVersion.Game.TR4, staticSlot);

        // The second moveable gets the slot of its name, the third one has the same name, and the last one an unknown one. The statics are the same without the last one.
        old.Moveables.AddRange([new() { ObjectID = 0, NumPointers = 1 }, new() { ObjectID = 0, NumPointers = 1 }, new() { ObjectID = 0, NumPointers = 1 }, new() { ObjectID = 0, NumPointers = 1 }]);
        old.Statics.AddRange([new() { ObjectId = 0 }, new() { ObjectId = 0 }, new() { ObjectId = 0 }]);
        old.LegacyNames.AddRange(["LARA", moveable, moveable, "NOTHING", "PLANT0", wadStatic, wadStatic]);

        Wad2 wad = Tr4WadOperations.ConvertTr4Wad(old, null);

        CollectionAssert.AreEqual(
            new (WadLoadNoteKind, IWadObjectId?)[]
            {
                (WadLoadNoteKind.ObjectRenumbered, new WadMoveableId(moveableSlot)), (WadLoadNoteKind.ObjectLeftOut, new WadMoveableId(0)), (WadLoadNoteKind.ObjectLeftOut, new WadMoveableId(0)),
                (WadLoadNoteKind.ObjectRenumbered, new WadStaticId(staticSlot)), (WadLoadNoteKind.ObjectLeftOut, new WadStaticId(0))
            },
            wad.LoadNotes.Select(static note => (note.Kind, note.Id)).ToArray());

        Assert.AreEqual((2, 2), (wad.Moveables.Count, wad.Statics.Count));
    }

    [TestMethod]
    public void CommandsThatCannotBeRead_AreTold()
    {
        CatalogSetup.EnsureLoaded();

        Tr4Wad old = CreateTr4Wad();

        old.Moveables.Add(new() { ObjectID = 5, NumPointers = 1 });
        old.Animations.AddRange([new() { FrameDuration = 1 }, new() { FrameDuration = 1, NumCommands = 2 }]);
        old.Commands.AddRange([(short)WadAnimCommandType.EmptyHands, 99, 0]);

        AssertTold(Tr4WadOperations.ConvertTr4Wad(old, null));

        var level = new TrLevel { Version = TRVersion.Game.TR4, Name = "Level", TextureMap32 = new byte[256 * 256 * 4] };

        level.Meshes.Add(new() { Vertices = [], Normals = [], Lights = [], TexturedQuads = [], TexturedTriangles = [], ColoredQuads = [], ColoredTriangles = [] });
        level.RealPointers.Add(0);
        level.Moveables.Add(new() { ObjectID = 5, NumMeshes = 1 });
        level.Animations.AddRange([new() { FrameRate = 1 }, new() { FrameRate = 1, NumAnimCommands = 2 }]);
        level.AnimCommands.AddRange([(short)WadAnimCommandType.EmptyHands, 99, 0]);

        AssertTold(TrLevelOperations.ConvertTrLevel(level));

        static void AssertTold(Wad2 wad)
        {
            WadLoadNote note = wad.LoadNotes.Single();

            Assert.AreEqual((WadLoadNoteKind.CommandsLeftOut, new WadMoveableId(5), 1), (note.Kind, note.Id, note.Animation));
            Assert.AreEqual(1, wad.Moveables[new WadMoveableId(5)].Animations[1].AnimCommands.Count, "The command before it stays.");
        }
    }

    private static Tr4Wad CreateTr4Wad()
    {
        var wad = new Tr4Wad { FileName = "Old.wad", BaseName = "Old" };

        wad.Meshes.Add(new() { Vertices = [], Normals = [], Shades = [], Polygons = [] });
        wad.RealPointers.Add(0);

        return wad;
    }
}
