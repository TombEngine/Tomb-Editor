using System.Xml.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.Wad.Catalog;

/// <summary>
/// The objects, sprites and sounds of the classic engines lead to their counterparts in Tomb Engine. The numbers of the classic engines are those of TRX, tr2main, tomb3, tomb4, tomb5 and TRNG CE,
/// the names and numbers of Tomb Engine are those of its <c>game_object_ids.h</c> and <c>sound_effects.h</c>.
/// </summary>
[TestClass]
public class TombEngineSlotTests
{
    // Names that Tomb Engine does not have: there is no such object in it, or several could be meant.
    private static readonly string[] s_namesWithoutObject =
    [
        "TR1 150 KEY_ITEM_COMBO1",
        "TR2 88 BELL",
        "TR4 161 TRIPWIRE",
        "TR5 27 LARA_EXTRA_MESH3"
    ];

    // The later object of a group replaces the earlier ones when a whole wad is converted.
    private static readonly string[] s_sharedSlots =
    [
        "TR1 12 13 LION",
        "TR1 127 148 PICKUP_ITEM1",
        "TR1 133 145 KEY_ITEM1",
        "TR1 134 146 KEY_ITEM2",
        "TR1 166 207 GUN_FLASH",
        "TR2 1 4 PISTOLS_ANIM",
        "TR2 32 33 MP_WITH_STICK",
        "TR2 55 57 CRUMBLING_FLOOR",
        "TR2 157 159 PISTOLS_ITEM",
        "TR2 164 166 PISTOLS_AMMO_ITEM",
        "TR3 56 61 MP_WITH_GUN",
        "TR3 66 67 68 LASER_BEAM",
        "TR3 324 325 326 327 328 COLOR_LIGHT"
    ];

    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 11, "")]
    [DataRow(TRVersion.Game.TR1, 14, "")]
    [DataRow(TRVersion.Game.TR1, 17, "")]
    [DataRow(TRVersion.Game.TR1, 52, "ANIMATING100")]
    [DataRow(TRVersion.Game.TR1, 54, "FALLING_SANDBAG")]
    [DataRow(TRVersion.Game.TR1, 65, "TRAPDOOR1")]
    [DataRow(TRVersion.Game.TR1, 66, "TRAPDOOR2")]
    [DataRow(TRVersion.Game.TR1, 77, "ANIMATING108")]
    [DataRow(TRVersion.Game.TR1, 80, "ANIMATING111")]
    [DataRow(TRVersion.Game.TR1, 147, "ANIMATING112")]
    [DataRow(TRVersion.Game.TR1, 179, "FLAME_EMITTER")]
    [DataRow(TRVersion.Game.TR1, 182, "ANIMATING107")]
    [DataRow(TRVersion.Game.TR1, 189, "HAIR_PRIMARY")]
    [DataRow(TRVersion.Game.TR2, 26, "")]
    [DataRow(TRVersion.Game.TR2, 27, "")]
    [DataRow(TRVersion.Game.TR2, 91, "SNOWMOBILE_TRACKS")]
    [DataRow(TRVersion.Game.TR2, 95, "FAN")]
    [DataRow(TRVersion.Game.TR2, 97, "MESHSWAP1")]
    [DataRow(TRVersion.Game.TR2, 98, "MESHSWAP2")]
    [DataRow(TRVersion.Game.TR2, 99, "MESHSWAP3")]
    [DataRow(TRVersion.Game.TR2, 155, "INVENTORY_KEYS")]
    [DataRow(TRVersion.Game.TR2, 164, "PISTOLS_AMMO_ITEM")]
    [DataRow(TRVersion.Game.TR2, 170, "GRENADE_AMMO1_ITEM")]
    [DataRow(TRVersion.Game.TR2, 215, "ANIMATING3")]
    [DataRow(TRVersion.Game.TR2, 226, "ANIMATING4")]
    [DataRow(TRVersion.Game.TR2, 240, "GUN_FLASH")]
    [DataRow(TRVersion.Game.TR2, 241, "GUN_FLASH2")]
    [DataRow(TRVersion.Game.TR2, 245, "SCUBA_HARPOON")]
    [DataRow(TRVersion.Game.TR2, 251, "EMBER_EMITTER")]
    [DataRow(TRVersion.Game.TR2, 253, "FLAME_EMITTER")]
    [DataRow(TRVersion.Game.TR2, 262, "")]
    [DataRow(TRVersion.Game.TR2, 264, "EARTHQUAKE")]
    [DataRow(TRVersion.Game.TR3, 6, "HK_ANIM")]
    [DataRow(TRVersion.Game.TR3, 12, "")]
    [DataRow(TRVersion.Game.TR3, 19, "UPV")]
    [DataRow(TRVersion.Game.TR3, 67, "LASER_BEAM")]
    [DataRow(TRVersion.Game.TR3, 94, "SPIKED_FRAME,SLAMMING_DOORS")]
    [DataRow(TRVersion.Game.TR3, 106, "OVERHEAD_PULLEY_HOOK")]
    [DataRow(TRVersion.Game.TR3, 113, "FALLING_SPIKES")]
    [DataRow(TRVersion.Game.TR3, 119, "LARGE_FAN")]
    [DataRow(TRVersion.Game.TR3, 146, "STOPWATCH_ITEM")]
    [DataRow(TRVersion.Game.TR3, 160, "PISTOLS_ITEM")]
    [DataRow(TRVersion.Game.TR3, 165, "HK_ITEM")]
    [DataRow(TRVersion.Game.TR3, 168, "PISTOLS_AMMO_ITEM")]
    [DataRow(TRVersion.Game.TR3, 173, "HK_AMMO_ITEM")]
    [DataRow(TRVersion.Game.TR3, 175, "GRENADE_AMMO1_ITEM")]
    [DataRow(TRVersion.Game.TR3, 178, "FLARE_INV_ITEM")]
    [DataRow(TRVersion.Game.TR3, 179, "FLARE_ITEM")]
    [DataRow(TRVersion.Game.TR3, 318, "STROBE_LIGHT")]
    [DataRow(TRVersion.Game.TR3, 319, "ELECTRICAL_LIGHT")]
    [DataRow(TRVersion.Game.TR3, 321, "PULSE_LIGHT")]
    [DataRow(TRVersion.Game.TR3, 322, "BLINKING_LIGHT")]
    [DataRow(TRVersion.Game.TR3, 330, "FLAME_EMITTER")]
    [DataRow(TRVersion.Game.TR3, 331, "FLAME_EMITTER2")]
    [DataRow(TRVersion.Game.TR3, 332, "FLAME_EMITTER3")]
    [DataRow(TRVersion.Game.TR3, 334, "SMOKE_EMITTER_WHITE")]
    [DataRow(TRVersion.Game.TR3, 335, "SMOKE_EMITTER_BLACK")]
    [DataRow(TRVersion.Game.TR3, 336, "SMOKE_EMITTER")]
    [DataRow(TRVersion.Game.TR3, 347, "BATS_EMITTER_TR3")]
    [DataRow(TRVersion.Game.TR3, 366, "GUNSHELL")]
    [DataRow(TRVersion.Game.TR3, 367, "SHOTGUNSHELL")]
    [DataRow(TRVersion.Game.TR3, 370, "ANIMATING3")]
    [DataRow(TRVersion.Game.TR4, 93, "HAMMERHEAD")]
    [DataRow(TRVersion.Game.TR4, 115, "DART_EMITTER")]
    [DataRow(TRVersion.Game.TR4, 382, "SMOKE_EMITTER")]
    [DataRow(TRVersion.Game.TR4, 394, "PULSE_LIGHT")]
    [DataRow(TRVersion.Game.TR4, 395, "ELECTRICAL_LIGHT")]
    [DataRow(TRVersion.Game.TR4, 486, "ATTACK_SUB")]
    [DataRow(TRVersion.Game.TR4, 494, "")]
    [DataRow(TRVersion.Game.TR5, 43, "CROW")]
    [DataRow(TRVersion.Game.TR5, 71, "WILLOWISP")]
    [DataRow(TRVersion.Game.TR5, 95, "SPIDERS_EMITTER")]
    [DataRow(TRVersion.Game.TR5, 96, "")]
    [DataRow(TRVersion.Game.TR5, 116, "SPIKY_FLOOR")]
    [DataRow(TRVersion.Game.TR5, 136, "")]
    [DataRow(TRVersion.Game.TR5, 149, "EXPLOSION")]
    [DataRow(TRVersion.Game.TR5, 276, "CEILING_SWITCH1")]
    [DataRow(TRVersion.Game.TR5, 301, "")]
    [DataRow(TRVersion.Game.TR5, 324, "UNDERWATER_DOOR1")]
    [DataRow(TRVersion.Game.TR5, 326, "DOUBLE_DOORS1")]
    [DataRow(TRVersion.Game.TR5, 344, "CROSSBOW_BOLT")]
    [DataRow(TRVersion.Game.TR5, 356, "STOPWATCH_ITEM")]
    [DataRow(TRVersion.Game.TR5, 359, "PC_LOAD_INV_ITEM")]
    [DataRow(TRVersion.Game.TR5, 360, "PC_SAVE_INV_ITEM")]
    [DataRow(TRVersion.Game.TR5, 365, "SMOKE_EMITTER")]
    [DataRow(TRVersion.Game.TR5, 413, "FISHTANK")]
    public void AnObjectLeadsToItsCounterpart(TRVersion.Game version, int id, string expected)
    {
        IReadOnlyList<uint> slots = TrCatalog.GetMoveableTombEngineSlots(version, (uint)id);

        Assert.AreEqual(expected, string.Join(",", slots.Select(static slot => TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, slot))), $"{version} moveable {id}");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, "LARA", "0")]
    [DataRow(TRVersion.Game.TR4, "PISTOLS_ANIM", "1")]
    [DataRow(TRVersion.Game.TR4, "SMOKE_EMITTER", "382")]
    [DataRow(TRVersion.Game.TRNG, "PISTOLS_ANIM", "1")]
    [DataRow(TRVersion.Game.TR3, "SLAMMING_DOORS", "94")]
    [DataRow(TRVersion.Game.TR3, "LASER_BEAM", "66,67,68")]
    [DataRow(TRVersion.Game.TR1, "LARA_SKIN", "")]
    public void ASlotOfTombEngineLeadsBackToTheObjectsOfAnOlderGame(TRVersion.Game version, string name, string expected)
    {
        uint slot = TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, name, out _) ?? throw new ArgumentException(name);

        Assert.AreEqual(expected, string.Join(",", TrCatalog.GetMoveableSlotsOfTombEngine(version, slot)));
    }

    [TestMethod]
    [DataRow(460, "SKY_GRAPHICS")]
    [DataRow(494, "CUSTOM_SPRITES")]
    public void ASpriteSequenceOfTR4LeadsToItsCounterpart(int id, string expected)
    {
        uint? slot = TrCatalog.GetSpriteSequenceTombEngineSlot(TRVersion.Game.TR4, (uint)id);

        Assert.IsNotNull(slot);
        Assert.AreEqual(expected, TrCatalog.GetSpriteSequenceName(TRVersion.Game.TombEngine, slot.Value));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "77>444, 81>79, 98>453, 99>454, 120>424, 134>451, 151>325, 155>462, 170>105, 199>1197, 200>1198, 201>1196, 202>1149, 204>1199")]
    [DataRow(TRVersion.Game.TR2, "12>378, 120>504, 196>609, 204>147, 205>56, 210>682, 227>1200, 228>1201, 263>630, 317>642, 318>643, 325>393, 329>664, 337>612, 352>106, 354>677")]
    [DataRow(TRVersion.Game.TR3, "38>875, 135>539, 151>806, 176>180, 177>179, 201>720, 204>368, 208>802, 209>736, 212>863, 217>673, 218>683, 220>876, 227>854, 229>865, 230>864, 271>751, 279>625, 280>624, 299>788, 300>737, 334>839, 335>833, 336>726")]
    [DataRow(TRVersion.Game.TR5, "13>1137, 73>1015, 147>147, 158>929, 171>1100, 173>459, 177>179, 187>189, 189>189, 246>947, 255>1043, 272>802, 273>1040, 284>1041, 289>370, 293>371, 303>1054, 308>1035, 324>998, 335>343, 340>340, 341>1024, 342>342, 344>1021, 361>255, 362>255, 363>84, 364>85, 367>1023, 381>57")]
    public void ASoundLeadsToItsCounterpart(TRVersion.Game version, string expected)
    {
        foreach (string pair in expected.Split(", "))
        {
            uint[] ids = [.. pair.Split('>').Select(uint.Parse)];

            Assert.AreEqual(ids[1], TrCatalog.GetTombEngineSound(version, ids[0]), $"{version} sound {ids[0]} {TrCatalog.GetOriginalSoundName(version, ids[0])}");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 54, "Falling ceiling 2")]
    [DataRow(TRVersion.Game.TR2, 91, "Snowmobile tracks")]
    [DataRow(TRVersion.Game.TR2, 97, "Mesh swap 1")]
    [DataRow(TRVersion.Game.TR2, 98, "Mesh swap 2")]
    [DataRow(TRVersion.Game.TR2, 99, "Lara mesh swap")]
    [DataRow(TRVersion.Game.TR2, 100, "Text box frame")]
    [DataRow(TRVersion.Game.TR2, 262, "Final level counter / Lara cutscene placement")]
    [DataRow(TRVersion.Game.TR2, 264, "Earthquake")]
    [DataRow(TRVersion.Game.TR3, 12, "Vehicle extra")]
    [DataRow(TRVersion.Game.TR3, 19, "UPV")]
    [DataRow(TRVersion.Game.TR3, 82, "AI marker X3")]
    [DataRow(TRVersion.Game.TR3, 285, "Alarm sound")]
    [DataRow(TRVersion.Game.TR3, 317, "Lava emitter")]
    [DataRow(TRVersion.Game.TR3, 357, "Door bell")]
    [DataRow(TRVersion.Game.TR3, 358, "Lara alarm")]
    [DataRow(TRVersion.Game.TR5, 135, "Raising block 2")]
    [DataRow(TRVersion.Game.TR5, 149, "Explosion")]
    [DataRow(TRVersion.Game.TR5, 344, "Crossbow bolt")]
    [DataRow(TRVersion.Game.TR5, 413, "Fish tank")]
    [DataRow(TRVersion.Game.TR2, 221, "Boat pieces")]
    public void AnObjectHasTheNameOfWhatTheEngineDoesWithIt(TRVersion.Game version, int id, string expected)
        => Assert.AreEqual(expected, TrCatalog.GetMoveableName(version, (uint)id));

    [TestMethod]
    [DataRow(433, "CLASSIC_ROLLINGBALL", "CLASSIC_ROLLING_BALL")]
    [DataRow(434, "BIG_ROLLINGBALL", "BIG_ROLLING_BALL")]
    [DataRow(1004, "INVENTORY_POLAROID", "INVENTORY_PHOTO")]
    [DataRow(1056, "HIGH_OBJECT", "HIGH_OBJECT1")]
    [DataRow(1085, "DOPPLEGANGER_ORIGIN", "DOPPELGANGER_ORIGIN")]
    public void ARenamedTombEngineObjectShowsTheNameOfTheEngine_AndIsFoundUnderTheFormerNameToo(int id, string formerName, string name)
    {
        Assert.AreEqual(name, TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, (uint)id));
        Assert.AreEqual((uint)id, TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, name, out _));
        Assert.AreEqual((uint)id, TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, formerName, out _));
    }

    /// <summary>Tomb Engine draws the double of Lara with its own meshes.</summary>
    [TestMethod]
    public void TheDoubleOfLaraHasItsOwnBody()
        => Assert.AreEqual(222u, TrCatalog.GetMoveableSkin(TRVersion.Game.TombEngine, 222));

    [TestMethod]
    [DataRow(1195, "TEN_MOVING_LASER_LOOP")]
    [DataRow(1200, "TR2_ROLLING_BARREL_ROLL")]
    [DataRow(1201, "TR2_ROLLING_BARREL_STOP")]
    public void TheCatalogKnowsTheSoundsOfTombEngine(int id, string name)
        => Assert.AreEqual(name, TrCatalog.GetOriginalSoundName(TRVersion.Game.TombEngine, (uint)id));

    /// <summary>A name that the catalog of Tomb Engine does not have is dropped without a message to the user, so the object would get lost in a conversion.</summary>
    [TestMethod]
    public void EveryNameOfATombEngineSlotExists()
    {
        List<string> unknown = [];

        foreach (string version in new[] { "TR1", "TR2", "TR3", "TR4", "TR5" })
        {
            foreach (XElement element in ObjectsAndSprites(version))
            {
                foreach (string name in SlotNames(element))
                {
                    // The far-away versions of the objects of TR5 have no counterpart either.
                    if (TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, name, out _) is null && !name.EndsWith("_MIP", StringComparison.Ordinal))
                        unknown.Add($"{version} {element.Attribute("id")?.Value} {name}");
                }
            }
        }

        CollectionAssert.AreEquivalent(s_namesWithoutObject, unknown, string.Join(Environment.NewLine, unknown));
    }

    [TestMethod]
    public void EverySoundLeadsToASoundOfTombEngine()
    {
        IDictionary<uint, string> sounds = TrCatalog.GetAllSounds(TRVersion.Game.TombEngine);

        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR1, TRVersion.Game.TR2, TRVersion.Game.TR3, TRVersion.Game.TR4, TRVersion.Game.TR5 })
        {
            foreach (uint id in TrCatalog.GetAllSounds(version).Keys)
                Assert.IsTrue(sounds.ContainsKey(TrCatalog.GetTombEngineSound(version, id)), $"{version} sound {id}");
        }
    }

    [TestMethod]
    public void NoOtherObjectsShareASlot()
    {
        List<string> shared = [];

        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR1, TRVersion.Game.TR2, TRVersion.Game.TR3, TRVersion.Game.TR4, TRVersion.Game.TR5 })
        {
            IEnumerable<IGrouping<uint, uint>> groups = TrCatalog.GetAllMoveables(version).Keys
                .Where(id => TrCatalog.GetMoveableTombEngineSlots(version, id).Count > 0)
                .GroupBy(id => TrCatalog.GetMoveableTombEngineSlots(version, id)[0])
                .Where(static group => group.Count() > 1);

            foreach (IGrouping<uint, uint> group in groups)
                shared.Add($"{version} {string.Join(" ", group.Order())} {TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, group.Key)}");
        }

        CollectionAssert.AreEquivalent(s_sharedSlots, shared, string.Join(Environment.NewLine, shared));
    }

    private static IEnumerable<XElement> ObjectsAndSprites(string version)
        => Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Catalogs", "Engines", version), "*.xml")
            .SelectMany(static file => XDocument.Load(file).Descendants())
            .Where(static element => element.Name.LocalName is "moveable" or "sprite_sequence");

    private static string[] SlotNames(XElement element)
        => (element.Attribute("ten")?.Value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
