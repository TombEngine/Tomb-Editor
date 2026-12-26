using TestSupport;
using TombEditor.Commands.Placeables;
using TombLib.LevelData;
using TombLib.Wad.Catalog;

namespace TombEditor.Tests.Commands.Placeables;

/// <summary>
/// The object handbook that the program carries (<c>docs/level-objects.md</c>): every slot it names is one of its engine, no slot of a described engine is forgotten, what carries Lara is marked, and a
/// wish finds the object that answers it.
/// </summary>
[TestClass]
public class ObjectHandbookTests
{
    // The purpose goes into every answer of placeables.list, so it stays a short phrase.
    private const int LongestPurpose = 110;

    // Every slot of these engines that a wad can offer is described or listed as not worth placing. Of the others only a part is described.
    private static readonly TRVersion.Game[] s_wholeEngines =
        [TRVersion.Game.TombEngine, TRVersion.Game.TRNG, TRVersion.Game.TRNGCE, TRVersion.Game.TR1X, TRVersion.Game.TR2X, TRVersion.Game.TR3X];

    // Slots of the catalog of TR3 that TRX has no name for: they say so in the answer.
    private static readonly uint[] s_unknownToTr3X = [12, 272, 273, 276, 277, 278, 279];

    // All that Lara can stand on in Tomb Engine. A slot that is added here was read in the engine source first.
    private static readonly string[] s_floorsOfTombEngine =
    [
        "BRIDGE_FLAT", "BRIDGE_TILT1", "BRIDGE_TILT2", "BRIDGE_TILT3", "BRIDGE_TILT4",
        "TRAPDOOR1", "TRAPDOOR2", "TRAPDOOR3", "FLOOR_TRAPDOOR1", "FLOOR_TRAPDOOR2", "CEILING_TRAPDOOR1", "CEILING_TRAPDOOR2",
        "FALLING_BLOCK", "FALLING_BLOCK2", "CRUMBLING_FLOOR", "RAISING_BLOCK1", "RAISING_BLOCK2", "RAISING_BLOCK3", "RAISING_BLOCK4", "EXPANDING_PLATFORM", "TWOBLOCK_PLATFORM",
        "PUSHABLE_OBJECT_CLIMBABLE1", "PUSHABLE_OBJECT_CLIMBABLE2", "PUSHABLE_OBJECT_CLIMBABLE3", "PUSHABLE_OBJECT_CLIMBABLE4", "PUSHABLE_OBJECT_CLIMBABLE5",
        "PUSHABLE_OBJECT_CLIMBABLE6", "PUSHABLE_OBJECT_CLIMBABLE7", "PUSHABLE_OBJECT_CLIMBABLE8", "PUSHABLE_OBJECT_CLIMBABLE9", "PUSHABLE_OBJECT_CLIMBABLE10"
    ];

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void EveryEngineReadsItsEntries_WithSlotsThatItHas()
    {
        foreach (TRVersion.Game game in Enum.GetValues<TRVersion.Game>())
        {
            // An unknown name, a slot that is described twice and a missing field throw here.
            ObjectHandbook.Chapter chapter = ObjectHandbook.Embedded.Of(game);
            IDictionary<uint, string> catalog = TrCatalog.GetAllMoveables(game);

            Assert.AreEqual(game == TRVersion.Game.TR1, chapter.Entries.Count == 0, game + ": only TR1 has no chapter.");

            foreach (ObjectHandbookEntry entry in chapter.Entries)
            {
                Assert.IsTrue(entry.Slots.All(catalog.ContainsKey), $"{game}: {entry.Names} has a slot that is not in the catalog.");
                Assert.IsTrue(entry.Purpose.Length <= LongestPurpose, $"{game}: the purpose of {entry.Names} has {entry.Purpose.Length} characters.");
                Assert.IsTrue(entry.CarriesLara || entry.Stand.StartsWith("no", StringComparison.Ordinal), $"{game}: {entry.Names} does not say whether Lara can stand on it.");
            }
        }
    }

    [TestMethod]
    public void NoSlotOfAWholeEngineIsForgotten()
    {
        foreach (TRVersion.Game game in s_wholeEngines)
        {
            ObjectHandbook.Chapter chapter = ObjectHandbook.Embedded.Of(game);
            uint[] known = game == TRVersion.Game.TR3X ? s_unknownToTr3X : [];

            string[] forgotten =
            [
                .. TrCatalog.GetAllMoveables(game)
                    .Where(slot => !TrCatalog.IsHidden(game, slot.Key) && !known.Contains(slot.Key))
                    .Where(slot => chapter.Find(slot.Key) is null && chapter.FindRemark(slot.Key) is null)
                    .Select(static slot => slot.Key + " " + slot.Value)
            ];

            Assert.AreEqual(0, forgotten.Length, game + ": " + string.Join(", ", forgotten));
        }
    }

    [TestMethod]
    public void TheObjectsThatCarryLaraInTombEngineAreMarked_AndNoOthers()
    {
        string[] marked =
        [
            .. ObjectHandbook.Embedded.Of(TRVersion.Game.TombEngine).Entries
                .Where(static entry => entry.CarriesLara)
                .SelectMany(static entry => entry.Slots)
                .Select(static slot => TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, slot))
        ];

        CollectionAssert.AreEquivalent(s_floorsOfTombEngine, marked);
    }

    [TestMethod]
    public void TrngTakesTheEntriesOfTr4_AndItsOwnFirst()
    {
        ObjectHandbook.Chapter tr4 = ObjectHandbook.Embedded.Of(TRVersion.Game.TR4);
        ObjectHandbook.Chapter trng = ObjectHandbook.Embedded.Of(TRVersion.Game.TRNG);

        uint fire = SlotOf("FLAME_EMITTER");
        uint pushable = SlotOf("PUSHABLE_OBJECT1");

        Assert.AreEqual(tr4.Find(fire)!.Purpose, trng.Find(fire)!.Purpose);
        Assert.IsFalse(tr4.Find(pushable)!.CarriesLara);
        Assert.IsTrue(trng.Find(pushable)!.CarriesLara, "TRNG has pushable blocks that Lara can stand on.");

        static uint SlotOf(string name)
            => TrCatalog.GetItemIndex(TRVersion.Game.TR4, name, out _) ?? throw new InvalidOperationException(name + " is not in the catalog.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, "fire", "FLAME_EMITTER")]
    [DataRow(TRVersion.Game.TombEngine, "Flames", "FLAME_EMITTER")]
    [DataRow(TRVersion.Game.TombEngine, "collapsing floor", "FALLING_BLOCK, FALLING_BLOCK2")]
    [DataRow(TRVersion.Game.TombEngine, "spikes in a pit", "TEETH_SPIKES")]
    [DataRow(TRVersion.Game.TombEngine, "a rope to swing on", "ROPE")]
    [DataRow(TRVersion.Game.TR1X, "fire", "flame_emitter")]
    [DataRow(TRVersion.Game.TR4, "fire", "FLAME_EMITTER")]
    [DataRow(TRVersion.Game.TR5, "fire", "FLAME_EMITTER")]
    public void AWishFindsTheObjectThatAnswersIt(TRVersion.Game game, string wish, string names)
        => Assert.AreEqual(names, ObjectSearch.Find(ObjectHandbook.Embedded.Of(game).Entries, wish)[0].Names);

    [TestMethod]
    public void AskingForSomethingToStandOnFindsOnlyWhatCarriesLara()
    {
        IReadOnlyList<ObjectHandbookEntry> found = ObjectSearch.Find(ObjectHandbook.Embedded.Of(TRVersion.Game.TombEngine).Entries, "something Lara can stand on");

        Assert.AreEqual(ObjectSearch.MostMatches, found.Count);
        Assert.IsTrue(found.All(static entry => entry.CarriesLara));
    }

    [TestMethod]
    public void AnUnknownSlotAMissingFieldAndASlotDescribedTwiceAreRefused()
    {
        const string Fields = "- wish: a\n- for: b\n- brings: c\n- needs: d\n";

        Assert.ThrowsException<FormatException>(static () => Read("### NO_SUCH_SLOT\n" + Fields + "- stand: no\n"));
        Assert.ThrowsException<FormatException>(static () => Read("### WOLF\n" + Fields));
        Assert.ThrowsException<FormatException>(static () => Read("### WOLF\n" + Fields + "- stand: no\n\n### WOLF\n" + Fields + "- stand: no\n"));

        ObjectHandbookEntry entry = Read("- stand: no\n\n### WOLF,\n  BEAR\n" + Fields).Entries.Single();

        Assert.AreEqual(("WOLF, BEAR", 2, "no"), (entry.Names, entry.Slots.Count, entry.Stand), "A long heading goes on in the next line, and the group gives the field that the entry lacks.");

        static ObjectHandbook.Chapter Read(string group)
            => new ObjectHandbook("# TombEngine\n\n## Animals\n\n" + group).Of(TRVersion.Game.TombEngine);
    }
}
