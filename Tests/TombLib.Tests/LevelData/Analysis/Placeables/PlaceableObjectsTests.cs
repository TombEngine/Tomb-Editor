using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Tests;

/// <summary>
/// What the loaded wads of a level offer to place (<see cref="PlaceableObjects"/>): each object once, from the first wad that has it, named by the catalog of the engine, with the category that
/// the engine catalogs and the property catalog of Tomb Engine give it through its Tomb Engine slot.
/// </summary>
[TestClass]
public class PlaceableObjectsTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void InATombEngineLevel_TheCategoriesComeFromThePropertyCatalogTheCatalogFlagsAndTheSlotFamilies()
    {
        var expected = new Dictionary<string, PlaceableCategory>(StringComparer.Ordinal)
        {
            ["LARA"] = PlaceableCategory.Lara,
            ["WOLF"] = PlaceableCategory.Enemy,
            ["CIRCULAR_SAW"] = PlaceableCategory.Trap,
            ["QUAD"] = PlaceableCategory.Vehicle,
            ["KEY_ITEM1"] = PlaceableCategory.KeyItem,
            ["PUZZLE_ITEM2_COMBO1"] = PlaceableCategory.PuzzleItem,
            ["KEY_HOLE3"] = PlaceableCategory.KeyHole,
            ["PUZZLE_DONE1"] = PlaceableCategory.PuzzleHole,
            ["SWITCH_TYPE1"] = PlaceableCategory.Switch,
            ["FLOOR_TRAPDOOR1"] = PlaceableCategory.Door,
            ["SLAMMING_DOORS"] = PlaceableCategory.Trap,
            ["THOR_HAMMER_HANDLE"] = PlaceableCategory.Trap,
            ["CLASSIC_ROLLING_BALL"] = PlaceableCategory.Trap,
            ["BIG_ROLLING_BALL"] = PlaceableCategory.Trap,
            ["HAMMER_ITEM"] = PlaceableCategory.Pickup,
            ["TRIBESMAN_WITH_DARTS"] = PlaceableCategory.Enemy,
            ["SMALLMEDI_ITEM"] = PlaceableCategory.Pickup,
            ["AI_GUARD"] = PlaceableCategory.AiObject,
            ["PISTOLS_ANIM"] = PlaceableCategory.Internal,
            ["ROPE"] = PlaceableCategory.Other
        };

        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        foreach (string name in expected.Keys)
            AddMoveable(wad, MoveableId(TRVersion.Game.TombEngine, name));

        IReadOnlyList<Placeable> offered = PlaceableObjects.Of(Settings(TRVersion.Game.TombEngine, InMemoryWad.Create(wad)));

        foreach ((string name, PlaceableCategory category) in expected)
        {
            Placeable placeable = offered.Single(entry => entry.Name == name);

            Assert.AreEqual(category, placeable.Category, name);
            Assert.IsNull(placeable.TombEngineSlot, "A Tomb Engine level names the slots themselves.");
        }
    }

    [TestMethod]
    public void InAClassicLevel_TheCategoryIsReadFromTheTombEngineSlotThatTheCatalogMapsTheObjectTo()
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR1 };
        uint wolf = MoveableId(TRVersion.Game.TR1, "Wolf");
        uint medipack = MoveableId(TRVersion.Game.TR1, "Small medipack");

        AddMoveable(wad, WadMoveableId.Lara.TypeId);
        AddMoveable(wad, wolf);
        AddMoveable(wad, medipack);

        IReadOnlyList<Placeable> offered = PlaceableObjects.Of(Settings(TRVersion.Game.TR1, InMemoryWad.Create(wad)));

        Assert.AreEqual(PlaceableCategory.Lara, Moveable(offered, WadMoveableId.Lara.TypeId).Category);
        Assert.AreEqual(("Wolf", PlaceableCategory.Enemy, "WOLF"), Describe(offered, wolf), "The wolf of TR1 is an enemy because its Tomb Engine slot has enemy parameters.");
        Assert.AreEqual(("Small medipack", PlaceableCategory.Pickup, "SMALLMEDI_ITEM"), Describe(offered, medipack),
            "The catalog of TR1 names the medipack in words; its Tomb Engine slot tells that it is a pickup.");
    }

    [TestMethod]
    public void InATR4Level_TheTrapsAreToldByTheTrapFamiliesOfTheirTombEngineSlots()
    {
        string[] traps = ["SPIKEBALL", "DARTS", "DART_EMITTER", "FLOOR_4BLADE", "TEETH_SPIKES", "ROLLINGBALL", "HAMMER"];
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        foreach (string name in traps)
            AddMoveable(wad, MoveableId(TRVersion.Game.TR4, name));

        AddMoveable(wad, MoveableId(TRVersion.Game.TR4, "KEY_ITEM1"));

        IReadOnlyList<Placeable> offered = PlaceableObjects.Of(Settings(TRVersion.Game.TR4, InMemoryWad.Create(wad)));

        foreach (string name in traps)
            Assert.AreEqual(PlaceableCategory.Trap, offered.Single(entry => entry.Name == name).Category, name + " has no trap parameters in the property catalog; its slot name is in a trap family.");

        Assert.AreEqual(PlaceableCategory.KeyItem, offered.Single(static entry => entry.Name == "KEY_ITEM1").Category);
        Assert.AreEqual(traps.Length, offered.Count(static entry => entry.Category == PlaceableCategory.Trap));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 38)]
    [DataRow(TRVersion.Game.TR2, 60)]
    [DataRow(TRVersion.Game.TR3, 88)]
    [DataRow(TRVersion.Game.TR3, 89)]
    public void TheBouldersOfTheClassicEnginesAreTraps(TRVersion.Game version, int id)
        => Assert.AreEqual(PlaceableCategory.Trap, PlaceableCategories.OfMoveable(version, (uint)id));

    [TestMethod]
    public void EachObjectIsListedOnce_FromTheFirstLoadedWadThatHasIt_AndAWadThatIsNotLoadedOffersNothing()
    {
        var first = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        var second = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        uint keyItem = MoveableId(TRVersion.Game.TombEngine, "KEY_ITEM1");
        uint door = MoveableId(TRVersion.Game.TombEngine, "DOOR_TYPE1");

        AddMoveable(first, keyItem);
        first.Statics.Add(new WadStaticId(3), new WadStatic(new WadStaticId(3)) { Shatter = true });
        first.Statics.Add(new WadStaticId(4), new WadStatic(new WadStaticId(4)));

        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(2));
        sequence.Sprites.Add(new WadSprite());
        sequence.Sprites.Add(new WadSprite());
        first.SpriteSequences.Add(sequence.Id, sequence);

        AddMoveable(second, door);
        AddMoveable(second, keyItem);

        IReadOnlyList<Placeable> offered = PlaceableObjects.Of(Settings(TRVersion.Game.TombEngine, new ReferencedWad(), InMemoryWad.Create(first), InMemoryWad.Create(second)));

        CollectionAssert.AreEqual(
            new[] { (PlaceableKind.Moveable, Math.Min(keyItem, door)), (PlaceableKind.Moveable, Math.Max(keyItem, door)), (PlaceableKind.Static, 3u), (PlaceableKind.Static, 4u), (PlaceableKind.SpriteSequence, 2u) },
            offered.Select(static entry => (entry.Kind, entry.Id)).ToArray(),
            "The moveables come first, then the static meshes, then the sprite sequences, each kind by slot id and each object once.");

        Placeable key = Moveable(offered, keyItem);
        Placeable doorEntry = Moveable(offered, door);

        Assert.AreEqual((1, 2), (key.Wad, key.WadCount), "The level uses the object of the first loaded wad; the wad that is not loaded keeps its index.");
        Assert.AreEqual((2, 1), (doorEntry.Wad, doorEntry.WadCount));
        Assert.AreEqual(PlaceableCategory.Shatterable, offered.Single(static entry => entry.Kind == PlaceableKind.Static && entry.Id == 3).Category, "A Tomb Engine wad can mark a static mesh to shatter.");
        Assert.AreEqual(PlaceableCategory.Other, offered.Single(static entry => entry.Kind == PlaceableKind.Static && entry.Id == 4).Category);
        Assert.AreEqual(2, offered.Single(static entry => entry.Kind == PlaceableKind.SpriteSequence).Frames);
    }

    private static (string Name, PlaceableCategory Category, string? TombEngineSlot) Describe(IReadOnlyList<Placeable> offered, uint id)
    {
        Placeable placeable = Moveable(offered, id);

        return (placeable.Name, placeable.Category, placeable.TombEngineSlot);
    }

    private static Placeable Moveable(IReadOnlyList<Placeable> offered, uint id)
        => offered.Single(entry => entry.Kind == PlaceableKind.Moveable && entry.Id == id);

    private static uint MoveableId(TRVersion.Game version, string name)
    {
        uint? id = TrCatalog.GetItemIndex(version, name, out bool isMoveable);

        Assert.IsTrue(id.HasValue && isMoveable, name + " is a moveable of the catalog of " + version + ".");

        return id.Value;
    }

    private static void AddMoveable(Wad2 wad, uint id)
        => wad.Moveables.Add(new WadMoveableId(id), new WadMoveable(new WadMoveableId(id)));

    private static LevelSettings Settings(TRVersion.Game version, params ReferencedWad[] wads)
    {
        var settings = new LevelSettings { GameVersion = version };

        settings.Wads.AddRange(wads);

        return settings;
    }
}
