using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Numerics;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Placeables;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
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
        (PlaceableListResult first, PlaceableListResult second) = WithWads(static workspace => (
            Run(workspace, "{\"category\": \"keyItem\", \"limit\": 3}"),
            Run(workspace, "{\"category\": \"keyItem\", \"offset\": 3, \"limit\": 3}")));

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
        (PlaceableListResult all, PlaceableListResult withInternal, PlaceableListResult byName, PlaceableListResult statics) = WithWads(static workspace => (
            Run(workspace, "{}"),
            Run(workspace, "{\"includeInternal\": true}"),
            Run(workspace, "{\"name\": \"wolf\"}"),
            Run(workspace, "{\"kind\": \"static\"}")));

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

        (PlaceableListResult offered, ObjectDetailsResult placed) = WithWads(workspace =>
        {
            workspace.Level.Settings.Wads[0].Wad.Statics[staticId].Mesh.VertexPositions.AddRange([new Vector3(0.0f, 0.0f, 0.0f), new Vector3(200.0f, 381.0f, 100.0f)]);

            var instance = new StaticInstance { WadObjectId = staticId, Scale = 2.0f };
            workspace.Room.AddObject(workspace.Level, instance);

            var book = new ObjectAddressBook(workspace.Level);

            return (Run(workspace, "{\"kind\": \"static\"}"), ObjectDetailsReader.Read(workspace.Level, book, book.Find(instance)!));
        });

        Assert.AreEqual(new MeasuredSize(200, 381, 100, 0.5f), offered.Objects.Single().Size);
        Assert.AreEqual(new MeasuredSize(400, 762, 200, 1.0f), placed.Size);
    }

    [TestMethod]
    public void ASizeIsComparedWithTheHeadroomOfTheLevel()
    {
        var staticId = new WadStaticId(9);

        (PlaceableListResult offered, ObjectDetailsResult placed) = WithWads(workspace =>
        {
            workspace.Level.Settings.MovementProfile = MovementProfile.Default with { Headroom = 500 };
            workspace.Level.Settings.Wads[0].Wad.Statics[staticId].Mesh.VertexPositions.AddRange([new Vector3(0.0f, 0.0f, 0.0f), new Vector3(200.0f, 250.0f, 100.0f)]);

            var instance = new StaticInstance { WadObjectId = staticId, Scale = 2.0f };
            workspace.Room.AddObject(workspace.Level, instance);

            var book = new ObjectAddressBook(workspace.Level);

            return (Run(workspace, "{\"kind\": \"static\"}"), ObjectDetailsReader.Read(workspace.Level, book, book.Find(instance)!));
        });

        Assert.AreEqual(new MeasuredSize(200, 250, 100, 0.5f), offered.Objects.Single().Size);
        Assert.AreEqual(new MeasuredSize(400, 500, 200, 1.0f), placed.Size);
    }

    [TestMethod]
    public void AStaticMeshIsNamedByItsMesh_AndAPlacedObjectNamesItsWadWhenThereAreSeveral()
    {
        var staticId = new WadStaticId(9);

        (PlaceableListResult offered, ObjectSummary[] before, ObjectSummary[] after) = WithWads(workspace =>
        {
            LevelSettings settings = workspace.Level.Settings;
            settings.Wads[0].Wad.Statics[staticId].Mesh.Name = "Red_Car";
            workspace.Room.AddObject(workspace.Level, new StaticInstance { WadObjectId = staticId });

            ObjectSummary[] one = List(workspace);
            settings.Wads.Insert(0, InMemoryWad.Create(new Wad2 { GameVersion = TRVersion.Game.TombEngine }));

            return (Run(workspace, "{\"name\": \"car\"}"), one, List(workspace));
        });

        Assert.AreEqual((9u, "Red_Car"), (offered.Objects.Single().ItemId, offered.Objects.Single().Mesh), "The name filter reads the name of the mesh too.");

        ObjectSummary placed = before.Single(static summary => summary.Kind == "static" && summary.Mesh == "Red_Car");

        Assert.IsNull(placed.Wad, "With one wad every object comes from it.");
        Assert.AreEqual(1, after.Single(summary => summary.Index == placed.Index).Wad, "The first wad does not have the static mesh.");

        static ObjectSummary[] List(Workspace workspace)
            => [.. HostRuns.Run(workspace, ObjectsCommandIds.List, "{\"room\": " + Array.IndexOf(workspace.Level.Rooms, workspace.Room) + "}", asAgent: true).ReadValue<ObjectListResult>()!.Objects];
    }

    [TestMethod]
    public void APageThatCannotBeRead_IsRefusedAsInvalidArguments()
    {
        (CommandRunResult noLimit, CommandRunResult tooLarge, CommandRunResult negative) = WithWads(static workspace => (
            HostRuns.Run(workspace, PlaceablesCommandIds.List, "{\"limit\": 0}", asAgent: true),
            HostRuns.Run(workspace, PlaceablesCommandIds.List, "{\"limit\": " + (AnswerPage.MaxLimit + 1) + "}", asAgent: true),
            HostRuns.Run(workspace, PlaceablesCommandIds.List, "{\"offset\": -1}", asAgent: true)));

        Assert.AreEqual(CommandRunOutcome.InvalidArguments, noLimit.Outcome, noLimit.Message);
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, tooLarge.Outcome, tooLarge.Message);
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, negative.Outcome, negative.Message);
    }

    [TestMethod]
    public void AnObjectIsDescribedByItsNameOrItsId_WithTheSlotsThatTheWadsHold()
    {
        uint wolf = SlotOf("WOLF");

        (PlaceableDescribeResult byName, PlaceableDescribeResult byId, PlaceableListResult listed) = WithWads(workspace => (
            Describe(workspace, "{\"slots\": [\"FLAME_EMITTER\", \"wolf\"]}"),
            Describe(workspace, "{\"slots\": [\"" + wolf + "\"]}"),
            Run(workspace, "{\"name\": \"wolf\"}")));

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
        (PlaceableDescribeResult fire, PlaceableDescribeResult nothing, PlaceableDescribeResult index) = WithWads(static workspace => (
            Describe(workspace, "{\"wish\": \"fire\"}"),
            Describe(workspace, "{\"wish\": \"xylophone\"}"),
            Describe(workspace, "{}")));

        Assert.AreEqual("FLAME_EMITTER", fire.Objects[0].Names);
        Assert.IsTrue(fire.Objects.Count <= ObjectSearch.MostMatches);
        Assert.AreEqual((0, 1), (nothing.Objects.Count, nothing.Notes.Count));
        Assert.AreEqual(0, index.Objects.Count);
        CollectionAssert.Contains(index.Groups!.SelectMany(static group => group.Objects).ToList(), "FLAME_EMITTER");
    }

    [TestMethod]
    public void ASlotThatIsNotWorthPlacingSaysSo_AndWrongArgumentsAreRefused()
    {
        (PlaceableDescribeResult flame, CommandRunResult unknown, CommandRunResult both) = WithWads(static workspace => (
            Describe(workspace, "{\"slots\": [\"FLAME\"]}"),
            HostRuns.Run(workspace, PlaceablesCommandIds.Describe, "{\"slots\": [\"NO_SUCH_SLOT\"]}", asAgent: true),
            HostRuns.Run(workspace, PlaceablesCommandIds.Describe, "{\"slots\": [\"WOLF\"], \"wish\": \"wolf\"}", asAgent: true)));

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

        (ObjectResult fire, ObjectResult floor, ObjectResult mesh, ObjectResult sink) = WithWads(workspace => (
            Add(workspace, "\"moveable\", \"itemId\": " + flame),
            Add(workspace, "\"moveable\", \"itemId\": " + bridge),
            Add(workspace, "\"static\", \"itemId\": 9"),
            Add(workspace, "\"sink\"")));

        StringAssert.Contains(fire.Hint!.Brings, "sound");
        StringAssert.Contains(fire.Hint.Needs, "trigger");
        StringAssert.StartsWith(floor.Hint!.Stand, "yes");
        Assert.IsNull(mesh.Hint!.Brings);
        StringAssert.StartsWith(mesh.Hint.Stand, "no");
        Assert.IsNull(sink.Hint);

        static ObjectResult Add(Workspace workspace, string kind)
        {
            CommandRunResult run = HostRuns.Run(workspace, ObjectsCommandIds.Add, "{\"room\": 0, \"x\": 1, \"z\": 1, \"kind\": " + kind + "}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            return run.ReadValue<ObjectResult>()!;
        }
    }

    private static uint SlotOf(string name)
        => TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, name, out _) ?? throw new InvalidOperationException(name + " is not in the catalog.");

    private static PlaceableDescribeResult Describe(Workspace workspace, string argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(workspace, PlaceablesCommandIds.Describe, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

        return run.ReadValue<PlaceableDescribeResult>()!;
    }

    private static PlaceableListResult Run(Workspace workspace, string argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(workspace, PlaceablesCommandIds.List, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

        return run.ReadValue<PlaceableListResult>()!;
    }

    // The fixture level (Tomb Engine) with one wad: Lara, a wolf, the pistol animations, five key items and a static mesh.
    private static T WithWads<T>(Func<Workspace, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            workspace.Level.Settings.Wads.Add(InMemoryWad.Create(FixtureWad()));
            value = body(workspace);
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
