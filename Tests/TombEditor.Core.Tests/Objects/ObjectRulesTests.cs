using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombEditor.Objects;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Objects;

/// <summary>The ids that new objects get, the objects whose model is missing, and the objects that are selected together.</summary>
[TestClass]
public sealed class ObjectRulesTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TRNG, "id 0, id 1, id 2")]
    [DataRow(TRVersion.Game.TR4, "none, none, none")]
    [DataRow(TRVersion.Game.TR3, "none, none, none")]
    public void AnEngineWithScriptIds_GivesTheMembersOfAGroupOneToo(TRVersion.Game game, string expected)
    {
        Level level = Level.CreateSimpleLevel(game);
        StaticInstance[] added = [new(), new(), new()];

        foreach (StaticInstance instance in added)
            level.Rooms[0].AddObject(level, instance);

        NewObjectIds.Give(level, [added[0], new ObjectGroup([added[1], added[2]])]);

        Assert.AreEqual(expected, string.Join(", ", added.Select(static instance => instance.ScriptId is { } id ? $"id {id}" : "none")));
        Assert.IsTrue(added.All(static instance => string.IsNullOrEmpty(instance.LuaName)));
    }

    [TestMethod]
    public void AnEngineWithNames_GivesEveryObjectANameOfItsOwn_AndKeepsTheOnesThatAreThere()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var kept = new StaticInstance { LuaName = "statue" };
        StaticInstance[] added = [new(), kept, new(), new()];

        foreach (StaticInstance instance in added)
            level.Rooms[0].AddObject(level, instance);

        NewObjectIds.Give(level, [added[0], kept, new ObjectGroup([added[2], added[3]])]);

        Assert.AreEqual("statue", kept.LuaName);
        Assert.AreEqual(4, added.Select(static instance => instance.LuaName).Distinct().Count());
        Assert.IsTrue(added.All(static instance => !string.IsNullOrEmpty(instance.LuaName) && instance.ScriptId is null));
    }

    [TestMethod]
    public void AnObjectIsMissing_WhenNoWadOrGeometryShowsIt()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        wad.Statics.Add(new WadStaticId(5), new WadStatic(new WadStaticId(5)));
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        InMemoryWad.AddMoveable(level.Settings, new WadMoveableId(5));

        PositionBasedObjectInstance[] missing =
        [
            new MoveableInstance { WadObjectId = new WadMoveableId(6) },
            new StaticInstance { WadObjectId = new WadStaticId(6) },
            new ImportedGeometryInstance()
        ];

        PositionBasedObjectInstance[] present =
        [
            new MoveableInstance { WadObjectId = new WadMoveableId(5) },
            new StaticInstance { WadObjectId = new WadStaticId(5) },
            new ImportedGeometryInstance { Model = new ImportedGeometry() },
            new CameraInstance()
        ];

        foreach (PositionBasedObjectInstance instance in present.Concat(missing))
            level.Rooms[0].AddObject(level, instance);

        CollectionAssert.AreEqual(missing, MissingObjects.Of(level, level.Rooms[0]).ToList());
    }

    [TestMethod]
    public void ObjectsAreSelectedTogether_UntilOneIsLeft()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        var first = new CameraInstance();
        var second = new SinkInstance();
        var trigger = new TriggerInstance(new(1, 1, 1, 1));

        level.Rooms[0].AddObject(level, first);
        level.Rooms[0].AddObject(level, second);

        Assert.AreSame(first, ObjectGroups.Toggle(null, first));
        Assert.AreSame(first, ObjectGroups.Toggle(trigger, first), "A trigger is not selected together with objects.");
        Assert.IsNull(ObjectGroups.Toggle(first, first));

        var both = (ObjectGroup)ObjectGroups.Toggle(first, second)!;

        CollectionAssert.AreEquivalent(new List<PositionBasedObjectInstance> { first, second }, both.ToList());
        Assert.AreSame(second, ObjectGroups.Toggle(both, first));
        Assert.AreEqual(2, both.Count(), "The group that was selected stays as it is.");
    }
}
