using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An edit of an extension gives the level that the same work by hand gives, also after an undo and a redo.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelEditsByHandTests
{
    private static readonly Vector3 s_color = new(0.5f, 1.25f, 2);

    // The place of the middle of a sector of the hall, where the editor puts an object.
    private static readonly VectorInt2 s_sector = new(3, 4);

    private static readonly Dictionary<string, (Func<LevelEditRig, LevelChange[]> Edit, Action<LevelEditRig> ByHand)> s_pairs = new()
    {
        ["move"] = (
            static rig => [new ChangeObject(rig.IdOf(rig.Wolf)) { Position = rig.Wolf.WorldPosition + new Vector3(512, -128, 256) }],
            static rig => rig.Workspace.Get<ObjectTransforms>().MoveBy(rig.Wolf, new Vector3(512, -128, 256))),
        ["move to another room"] = (
            static rig => [new ChangeObject(rig.IdOf(rig.Lamp)) { Room = rig.IdOf(rig.Attic) }],
            static rig => rig.Workspace.Get<ObjectEdits>().MoveToRoom(rig.Lamp, rig.Attic)),
        ["turn"] = (
            static rig => [new ChangeObject(rig.IdOf(rig.Lamp)) { RotationY = 405, RotationX = -30 }],
            static rig =>
            {
                rig.Workspace.Get<ObjectTransforms>().TurnBy(rig.Lamp, RotationAxis.Y, 405, false);
                rig.Workspace.Get<ObjectTransforms>().TurnBy(rig.Lamp, RotationAxis.X, -30, false);
            }),
        ["scale"] = (
            static rig => [new ChangeObject(rig.IdOf(rig.Tree)) { Scale = 1.5f }],
            static rig =>
            {
                rig.Workspace.Undo.PushObjectTransformed(rig.Tree);
                rig.Workspace.Get<ObjectTransforms>().ScaleTo(rig.Tree, 1.5f, 0);
                rig.Workspace.Document.MarkChanged();
            }),
        ["color"] = (
            static rig => [new ChangeObject(rig.IdOf(rig.Lamp)) { Color = s_color }, new ChangeObject(rig.IdOf(rig.Tree)) { Color = s_color }],
            static rig =>
            {
                foreach (PositionBasedObjectInstance instance in new PositionBasedObjectInstance[] { rig.Lamp, rig.Tree })
                {
                    rig.Workspace.Undo.PushObjectPropertyChanged(instance);
                    rig.Workspace.Get<ObjectColors>().Apply((IColorable)instance, s_color);
                }
            }),
        ["OCB, text and sound"] = (
            static rig => [new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = -7 }, new ChangeObject(rig.IdOf(rig.Memo)) { Text = "Key" }, new ChangeObject(rig.IdOf(rig.Sound)) { Sound = 12 }],
            static rig =>
            {
                rig.Workspace.Undo.PushObjectPropertiesChanged([rig.Wolf, rig.Memo, rig.Sound]);
                rig.Wolf.Ocb = -7;
                rig.Memo.Text = "Key";
                rig.Sound.SoundId = 12;
            }),
        ["slot"] = (
            static rig => [new ChangeObject(rig.IdOf(rig.Wolf)) { Slot = new WadSlot(WadObjectKind.Moveable, LevelEditRig.BearSlot) }],
            static rig => rig.Workspace.Get<ObjectEdits>().Replace(rig.Level.Rooms, new MoveableInstance { WadObjectId = new WadMoveableId(LevelEditRig.WolfSlot) },
                new MoveableInstance { WadObjectId = new WadMoveableId(LevelEditRig.BearSlot) }, false, false)),
        ["delete, with the trigger"] = (
            static rig => [new DeleteObject(rig.IdOf(rig.Wolf)), new DeleteObject(rig.IdOf(rig.Lamp))],
            static rig => rig.Workspace.Get<ObjectDeletion>().Delete([rig.Wolf, rig.Lamp])),
        ["add"] = (
            static rig =>
            [
                Add(rig, LevelObjectKind.Moveable) with { Slot = new WadSlot(WadObjectKind.Moveable, LevelEditRig.BearSlot) },
                Add(rig, LevelObjectKind.Static) with { Slot = new WadSlot(WadObjectKind.Static, LevelEditRig.BushSlot) },
                Add(rig, LevelObjectKind.Light),
                Add(rig, LevelObjectKind.Light) with { Type = "Sun" },
                Add(rig, LevelObjectKind.Camera),
                Add(rig, LevelObjectKind.Sink),
                Add(rig, LevelObjectKind.SoundSource),
                Add(rig, LevelObjectKind.Memo)
            ],
            static rig => Place(rig,
            [
                new MoveableInstance { WadObjectId = new WadMoveableId(LevelEditRig.BearSlot) }, new StaticInstance { WadObjectId = new WadStaticId(LevelEditRig.BushSlot) }, new LightInstance(LightType.Point),
                new LightInstance(LightType.Sun), new CameraInstance(), new SinkInstance(), new SoundSourceInstance(), new MemoInstance()
            ])),
        ["add volumes"] = (
            static rig => [Add(rig, LevelObjectKind.Volume) with { Size = new Vector3(512) }, Add(rig, LevelObjectKind.Volume) with { Type = "Sphere", Scale = 4 }],
            static rig => Place(rig, [new BoxVolumeInstance { Size = new Vector3(512) }, new SphereVolumeInstance { Scale = 4 }])),
        ["Lua name"] = (
            static rig => [new ChangeObject(rig.IdOf(rig.Wolf)) { LuaName = "leader" }],
            static rig => rig.Workspace.Get<ObjectProperties>().Rename(rig.Wolf, "leader")),
        ["name and tags of a room"] = (
            static rig => [new ChangeRoom(rig.IdOf(rig.Attic)) { Name = "Loft", Tags = ["Dark", "top"] }],
            static rig =>
            {
                rig.Workspace.Get<RoomNames>().Rename(rig.Attic, "Loft");
                rig.Workspace.Undo.PushRoomPropertiesChanged(rig.Attic);
                rig.Attic.Properties.Tags = ["dark", "top"];
            })
    };

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, "scale, add volumes, Lua name")]
    [DataRow(TRVersion.Game.TombEngine, "")]
    public void AnEditIsTheSameAsTheWorkByHand(TRVersion.Game version, string missing)
    {
        foreach ((string name, var pair) in s_pairs)
        {
            using var edited = new LevelEditRig(version);
            using var worked = new LevelEditRig(version);
            string before = edited.Save();

            Assert.AreEqual(before, worked.Save(), "The levels start the same.");

            LevelEditOutcome outcome = edited.Apply(pair.Edit(edited));

            if (missing.Split(", ").Contains(name))
            {
                Assert.AreEqual(LevelEditOutcomeKind.Refused, outcome.Kind, name);
                Assert.AreEqual(before, edited.Save(), name);
                continue;
            }

            Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, $"{name}: {outcome.Reason}");
            Assert.AreEqual(edited.Extension.Revision, outcome.Revision, name);

            pair.ByHand(worked);

            string after = edited.Save();
            Assert.AreNotEqual(before, after, name);
            Assert.AreEqual(worked.Save(), after, name);

            // Everything is one step of the edit, whatever number of steps the work by hand is.
            Assert.AreEqual("Tidy up", edited.Workspace.Undo.Bridge.NextUndoDescription, name);
            edited.Workspace.Undo.Undo();
            Assert.IsFalse(edited.Workspace.Undo.UndoPossible, name);

            while (worked.Workspace.Undo.UndoPossible)
                worked.Workspace.Undo.Undo();

            Assert.AreEqual(worked.Save(), edited.Save(), name + ", undone");

            // An object that comes back to its room is the last one there.
            if (name != "move to another room")
                Assert.AreEqual(before, edited.Save(), name + ", undone");

            edited.Workspace.Undo.Redo();
            Assert.AreEqual(after, edited.Save(), name + ", done again");
        }
    }

    private static AddObject Add(LevelEditRig rig, LevelObjectKind kind)
        => new(kind, rig.IdOf(rig.Hall), rig.Hall.WorldPos + rig.Hall.GetFloorMidpointPosition(s_sector.X, s_sector.Y));

    private static void Place(LevelEditRig rig, PositionBasedObjectInstance[] instances)
    {
        foreach (PositionBasedObjectInstance instance in instances)
            rig.Workspace.Get<ObjectServices>().Place(rig.Hall, s_sector, instance);
    }
}
