using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Numerics;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Placeables;
using TombEditor.Tests.Characterization;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The query of what the loaded wads offer to place (<c>placeables.list</c>): its filters by kind, category and name, the internal objects that it leaves out unless asked, its pages, and the
/// refusal of a page that cannot be read. And the query of what the objects do (<c>placeables.describe</c>): by slot, by wish and without either, and the hint that <c>objects.add</c> takes from the
/// same text.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PlaceablesQueryTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(PlaceablesCommandIds.List, CommandKind.Query, "Placeables.List"),
        new(PlaceablesCommandIds.Describe, CommandKind.Query, "Placeables.Describe")
    ];

    private static readonly string[] s_keyItems = ["KEY_ITEM1", "KEY_ITEM2", "KEY_ITEM3", "KEY_ITEM4", "KEY_ITEM5"];

    [TestMethod]
    public void TheCoresOfTheGroupAreQueriesWithTheirEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<PlaceablesCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void TheKeyItemsComeInPages_ThatSayHowManyMatchAndHowManyRemain()
    {
        (PlaceableListResult first, PlaceableListResult second) = WithWads(static editor => (
            Run(editor, "{\"category\": \"keyItem\", \"limit\": 3}"),
            Run(editor, "{\"category\": \"keyItem\", \"offset\": 3, \"limit\": 3}")));

        Assert.AreEqual(TRVersion.Game.TombEngine, first.Engine);
        Assert.AreEqual((5, 0, 2), (first.Total, first.Offset, first.Remaining));
        Assert.AreEqual((5, 3, 0), (second.Total, second.Offset, second.Remaining));
        CollectionAssert.AreEqual(s_keyItems, first.Objects.Concat(second.Objects).Select(static entry => entry.Name).ToArray(), "The two pages hold every key item once, by slot id.");
        Assert.IsTrue(first.Objects.All(static entry => entry.Kind == PlaceableKind.Moveable && entry.Category == PlaceableCategory.KeyItem && entry.Wad == 0 && entry.WadCount == 1));
        Assert.AreNotEqual(first.Fingerprint, second.Fingerprint);
    }

    [TestMethod]
    public void TheInternalObjectsAreLeftOutUnlessAskedFor_AndTheCategoryCountsCoverTheWholeWad()
    {
        (PlaceableListResult all, PlaceableListResult withInternal, PlaceableListResult byName, PlaceableListResult statics) = WithWads(static editor => (
            Run(editor, "{}"),
            Run(editor, "{\"includeInternal\": true}"),
            Run(editor, "{\"name\": \"wolf\"}"),
            Run(editor, "{\"kind\": \"static\"}")));

        Assert.IsFalse(all.Objects.Any(static entry => entry.Category == PlaceableCategory.Internal), "An internal object is not offered unless asked for.");
        Assert.AreEqual(all.Total + 1, withInternal.Total, "The wad has one internal object, the pistol animations.");
        Assert.AreEqual(1, all.Categories.Single(static count => count.Category == PlaceableCategory.Internal).Count, "The counts by category cover the whole wad, whatever the filters.");
        CollectionAssert.AreEqual(all.Categories.ToArray(), withInternal.Categories.ToArray());

        Assert.AreEqual(("WOLF", PlaceableCategory.Enemy), (byName.Objects.Single().Name, byName.Objects.Single().Category), "The name filter ignores case.");
        Assert.AreEqual((PlaceableKind.Static, 9u, 1), (statics.Objects.Single().Kind, statics.Objects.Single().ItemId, statics.Total));
        Assert.IsNull(statics.Objects.Single().Size, "A mesh without a vertex has no size.");
    }

    [TestMethod]
    public void TheSizeOfAStaticMeshIsListed_AndThatOfAPlacedOneHasItsScale()
    {
        var staticId = new WadStaticId(9);

        (PlaceableListResult offered, ObjectDetailsResult placed) = WithWads(editor =>
        {
            editor.Level.Settings.Wads[0].Wad.Statics[staticId].Mesh.VertexPositions.AddRange([new Vector3(0.0f, 0.0f, 0.0f), new Vector3(200.0f, 381.0f, 100.0f)]);

            var instance = new StaticInstance { WadObjectId = staticId, Scale = 2.0f };
            editor.SelectedRoom.AddObject(editor.Level, instance);

            var book = new ObjectAddressBook(editor.Level);

            return (Run(editor, "{\"kind\": \"static\"}"), ObjectDetailsReader.Read(editor.Level, book, book.Find(instance)!));
        });

        Assert.AreEqual(new MeasuredSize(200, 381, 100, 0.5f), offered.Objects.Single().Size);
        Assert.AreEqual(new MeasuredSize(400, 762, 200, 1.0f), placed.Size);
    }

    [TestMethod]
    public void ASizeIsComparedWithTheHeadroomOfTheLevel()
    {
        var staticId = new WadStaticId(9);

        (PlaceableListResult offered, ObjectDetailsResult placed) = WithWads(editor =>
        {
            editor.Level.Settings.MovementProfile = MovementProfile.Default with { Headroom = 500 };
            editor.Level.Settings.Wads[0].Wad.Statics[staticId].Mesh.VertexPositions.AddRange([new Vector3(0.0f, 0.0f, 0.0f), new Vector3(200.0f, 250.0f, 100.0f)]);

            var instance = new StaticInstance { WadObjectId = staticId, Scale = 2.0f };
            editor.SelectedRoom.AddObject(editor.Level, instance);

            var book = new ObjectAddressBook(editor.Level);

            return (Run(editor, "{\"kind\": \"static\"}"), ObjectDetailsReader.Read(editor.Level, book, book.Find(instance)!));
        });

        Assert.AreEqual(new MeasuredSize(200, 250, 100, 0.5f), offered.Objects.Single().Size);
        Assert.AreEqual(new MeasuredSize(400, 500, 200, 1.0f), placed.Size);
    }

    [TestMethod]
    public void AStaticMeshIsNamedByItsMesh_AndAPlacedObjectNamesItsWadWhenThereAreSeveral()
    {
        var staticId = new WadStaticId(9);

        (PlaceableListResult offered, ObjectSummary[] before, ObjectSummary[] after) = WithWads(editor =>
        {
            LevelSettings settings = editor.Level.Settings;
            settings.Wads[0].Wad.Statics[staticId].Mesh.Name = "Red_Car";
            editor.SelectedRoom.AddObject(editor.Level, new StaticInstance { WadObjectId = staticId });

            ObjectSummary[] one = List(editor);
            settings.Wads.Insert(0, InMemoryWad.Create(new Wad2 { GameVersion = TRVersion.Game.TombEngine }));

            return (Run(editor, "{\"name\": \"car\"}"), one, List(editor));
        });

        Assert.AreEqual((9u, "Red_Car"), (offered.Objects.Single().ItemId, offered.Objects.Single().Mesh), "The name filter reads the name of the mesh too.");

        ObjectSummary placed = before.Single(static summary => summary.Kind == "static" && summary.Mesh == "Red_Car");

        Assert.IsNull(placed.Wad, "With one wad every object comes from it.");
        Assert.AreEqual(1, after.Single(summary => summary.Index == placed.Index).Wad, "The first wad does not have the static mesh.");

        static ObjectSummary[] List(Editor editor)
            => [.. HostRuns.Run(editor, ObjectsCommandIds.List, "{\"room\": " + Array.IndexOf(editor.Level.Rooms, editor.SelectedRoom) + "}", asAgent: true).ReadValue<ObjectListResult>()!.Objects];
    }

    [TestMethod]
    public void APageThatCannotBeRead_IsRefusedAsInvalidArguments()
    {
        (CommandRunResult noLimit, CommandRunResult tooLarge, CommandRunResult negative) = WithWads(static editor => (
            HostRuns.Run(editor, PlaceablesCommandIds.List, "{\"limit\": 0}", asAgent: true),
            HostRuns.Run(editor, PlaceablesCommandIds.List, "{\"limit\": " + (AnswerPage.MaxLimit + 1) + "}", asAgent: true),
            HostRuns.Run(editor, PlaceablesCommandIds.List, "{\"offset\": -1}", asAgent: true)));

        Assert.AreEqual(CommandRunOutcome.InvalidArguments, noLimit.Outcome, noLimit.Message);
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, tooLarge.Outcome, tooLarge.Message);
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, negative.Outcome, negative.Message);
    }

    [TestMethod]
    public void AnObjectIsDescribedByItsNameOrItsId_WithTheSlotsThatTheWadsHold()
    {
        uint wolf = SlotOf("WOLF");

        (PlaceableDescribeResult byName, PlaceableDescribeResult byId, PlaceableListResult listed) = WithWads(editor => (
            Describe(editor, "{\"slots\": [\"FLAME_EMITTER\", \"wolf\"]}"),
            Describe(editor, "{\"slots\": [\"" + wolf + "\"]}"),
            Run(editor, "{\"name\": \"wolf\"}")));

        Assert.AreEqual(TRVersion.Game.TombEngine, byName.Engine);
        Assert.AreEqual(2, byName.Objects.Count);
        Assert.AreEqual(("FLAME_EMITTER", (string?)null), (byName.Objects[0].Names, byName.Objects[0].InWads), "The wad has no flame emitter.");
        StringAssert.Contains(byName.Objects[0].Brings, "sound");
        Assert.AreEqual(byName.Objects[1], byId.Objects.Single());
        Assert.AreEqual(wolf.ToString(), byId.Objects.Single().InWads);
        Assert.AreEqual(byId.Objects.Single().Purpose, listed.Objects.Single().Purpose, "The list says in a few words what the object is for.");
        Assert.AreEqual(0, byName.Notes.Count);
        Assert.IsNull(byName.Groups);
    }

    [TestMethod]
    public void AWishFindsWhatFits_AndNothingAskedAnswersTheNames()
    {
        (PlaceableDescribeResult fire, PlaceableDescribeResult nothing, PlaceableDescribeResult index) = WithWads(static editor => (
            Describe(editor, "{\"wish\": \"fire\"}"),
            Describe(editor, "{\"wish\": \"xylophone\"}"),
            Describe(editor, "{}")));

        Assert.AreEqual("FLAME_EMITTER", fire.Objects[0].Names);
        Assert.IsTrue(fire.Objects.Count <= ObjectSearch.MostMatches);
        Assert.AreEqual((0, 1), (nothing.Objects.Count, nothing.Notes.Count));
        Assert.AreEqual(0, index.Objects.Count);
        CollectionAssert.Contains(index.Groups!.SelectMany(static group => group.Objects).ToList(), "FLAME_EMITTER");
    }

    [TestMethod]
    public void ASlotThatIsNotWorthPlacingSaysSo_AndWrongArgumentsAreRefused()
    {
        (PlaceableDescribeResult flame, CommandRunResult unknown, CommandRunResult both) = WithWads(static editor => (
            Describe(editor, "{\"slots\": [\"FLAME\"]}"),
            HostRuns.Run(editor, PlaceablesCommandIds.Describe, "{\"slots\": [\"NO_SUCH_SLOT\"]}", asAgent: true),
            HostRuns.Run(editor, PlaceablesCommandIds.Describe, "{\"slots\": [\"WOLF\"], \"wish\": \"wolf\"}", asAgent: true)));

        Assert.AreEqual(0, flame.Objects.Count);
        StringAssert.Contains(flame.Notes.Single(), "Do not place");
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, unknown.Outcome, unknown.Message);
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, both.Outcome, both.Message);
    }

    [TestMethod]
    public void AnAddedObjectTellsWhatItBringsAndNeeds_AndAStaticMeshThatItIsNoFloor()
    {
        uint flame = SlotOf("FLAME_EMITTER");
        uint bridge = SlotOf("BRIDGE_FLAT");

        (ObjectResult fire, ObjectResult floor, ObjectResult mesh, ObjectResult sink) = WithWads(editor => (
            Add(editor, "\"moveable\", \"itemId\": " + flame),
            Add(editor, "\"moveable\", \"itemId\": " + bridge),
            Add(editor, "\"static\", \"itemId\": 9"),
            Add(editor, "\"sink\"")));

        StringAssert.Contains(fire.Hint!.Brings, "sound");
        StringAssert.Contains(fire.Hint.Needs, "trigger");
        StringAssert.StartsWith(floor.Hint!.Stand, "yes");
        Assert.IsNull(mesh.Hint!.Brings);
        StringAssert.StartsWith(mesh.Hint.Stand, "no");
        Assert.IsNull(sink.Hint);

        static ObjectResult Add(Editor editor, string kind)
        {
            CommandRunResult run = HostRuns.Run(editor, ObjectsCommandIds.Add, "{\"room\": 0, \"x\": 1, \"z\": 1, \"kind\": " + kind + "}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            return run.ReadValue<ObjectResult>()!;
        }
    }

    private static uint SlotOf(string name)
        => TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, name, out _) ?? throw new InvalidOperationException(name + " is not in the catalog.");

    private static PlaceableDescribeResult Describe(Editor editor, string argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(editor, PlaceablesCommandIds.Describe, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

        return run.ReadValue<PlaceableDescribeResult>()!;
    }

    private static PlaceableListResult Run(Editor editor, string argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(editor, PlaceablesCommandIds.List, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

        return run.ReadValue<PlaceableListResult>()!;
    }

    // The fixture level (Tomb Engine) with one wad: Lara, a wolf, the pistol animations, five key items and a static mesh.
    private static T WithWads<T>(Func<Editor, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (editor, _) =>
        {
            editor.Level.Settings.Wads.Add(InMemoryWad.Create(FixtureWad()));
            value = body(editor);
        });
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }

    private static Wad2 FixtureWad()
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        foreach (string name in (string[])["LARA", "WOLF", "PISTOLS_ANIM", .. s_keyItems])
        {
            var id = new WadMoveableId(SlotOf(name));

            wad.Moveables.Add(id, new WadMoveable(id));
        }

        wad.Statics.Add(new WadStaticId(9), new WadStatic(new WadStaticId(9)) { Mesh = new WadMesh() });

        return wad;
    }
}
