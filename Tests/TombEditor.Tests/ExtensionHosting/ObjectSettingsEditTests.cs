using System.IO;
using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Lights;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TestSupport;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An extension gives an object of each kind what its window or panel gives it, places each kind, and is refused what the engine of the level does not have.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ObjectSettingsEditTests
{
    private const uint DoorSlot = 10;

    private static readonly VectorInt2 s_ghostSector = new(5, 6);

    private static readonly LevelSurface s_step = new() { Heights = new CornerHeights(512, 512, 0, 512), Diagonal = SectorCorner.NorthWest, Step = new StepEnds(256, 128) };

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheSettingsOfEveryKind_AreTheSameAsByHand(TRVersion.Game version)
    {
        bool isTombEngine = version == TRVersion.Game.TombEngine;

        (string Name, Func<Kinds, ObjectChange> Change, Action<Kinds> ByHand)[] pairs =
        [
            ("light", static kinds => kinds.Change(kinds.Rig.Lamp) with
            {
                Type = "Point",
                Settings = new LightSettings { Intensity = -1.5f, InnerRange = 3, OuterRange = 7, Quality = LevelLightQuality.High, IsEnabled = false, IsObstructed = false, LightsRooms = false, LightsMoveables = false, LightsImportedGeometry = false }
            }, static kinds =>
            {
                LightEdits edits = kinds.Rig.Workspace.Get<LightEdits>();

                edits.Set(kinds.Rig.Lamp, 0, static (_, _) => false, static (light, _) =>
                {
                    (light.Type, light.Intensity, light.InnerRange, light.OuterRange, light.Quality) = (LightType.Point, -1.5f, 3, 7, LightQuality.High);
                    light.Enabled = light.IsObstructedByRoomGeometry = light.IsStaticallyUsed = light.IsDynamicallyUsed = light.IsUsedForImportedGeometry = false;
                });
            }),
            ("cone of a light", static kinds => kinds.Change(kinds.Rig.Lamp) with { Settings = new LightSettings { InnerAngle = 10, OuterAngle = 90 } },
                static kinds => kinds.ByHand(kinds.Rig.Lamp, static light => (light.InnerAngle, light.OuterAngle) = (10, 90))),
            ("moveable", kinds => kinds.Change(kinds.Rig.Wolf) with
            {
                Settings = new MoveableSettings { CodeBits = 21, IsInvisible = true, ClearsBody = isTombEngine ? null : true, HasNoReflection = isTombEngine ? true : null }
            }, static kinds => kinds.ByHand(kinds.Rig.Wolf, static wolf => (wolf.CodeBits, wolf.Invisible, wolf.ClearBody) = (21, true, true))),
            ("camera", kinds => kinds.Change(kinds.Rig.Camera) with { Settings = new CameraSettings { Mode = LevelCameraMode.Locked, MoveTimer = 31 } },
                static kinds => kinds.ByHand(kinds.Rig.Camera, static camera => (camera.CameraMode, camera.MoveTimer) = (CameraInstanceMode.Locked, 31))),
            ("flyby", static kinds => kinds.Change(kinds.Flyby) with
            {
                RotationY = 90,
                Settings = new FlybyCameraSettings { Sequence = 3, Number = 4, Timer = -5, Flags = 0x8001, Speed = 2.5f, FieldOfView = 60 }
            }, static kinds => kinds.ByHand(kinds.Flyby, static flyby =>
            {
                (flyby.Sequence, flyby.Number, flyby.Timer, flyby.Flags) = (3, 4, -5, 0x8001);
                (flyby.Speed, flyby.Fov, flyby.RotationY) = (2.5f, 60, 90);
            })),
            ("sink", static kinds => kinds.Change(kinds.Sink) with { Settings = new SinkSettings { Strength = 32 } }, static kinds => kinds.ByHand(kinds.Sink, static sink => sink.Strength = 31)),
            ("sound source", static kinds => kinds.Change(kinds.Rig.Sound) with { Settings = new SoundSourceSettings { Play = LevelSoundPlay.OnlyInFlipRoom } },
                static kinds => kinds.ByHand(kinds.Rig.Sound, static source => source.PlayMode = SoundSourcePlayMode.OnlyInAlternateRoom)),
            ("memo", static kinds => kinds.Change(kinds.Rig.Memo) with { Settings = new MemoSettings { IsAlwaysShown = true } }, static kinds => kinds.ByHand(kinds.Rig.Memo, static memo => memo.AlwaysDisplay = true)),
            ("imported geometry", static kinds => kinds.Change(kinds.Geometry) with
            {
                GeometryFile = kinds.OtherFile,
                Scale = 2,
                Settings = new ImportedGeometrySettings { Light = LevelGeometryLight.OwnColor, HasSharpEdges = true, IsHidden = true }
            }, static kinds =>
            {
                kinds.Rig.Workspace.Undo.PushObjectTransformed(kinds.Geometry);
                kinds.ByHand(kinds.Geometry, geometry =>
                {
                    (geometry.Model, geometry.Scale) = (kinds.Level.Settings.ImportedGeometries[1], 2);
                    (geometry.LightingModel, geometry.SharpEdges, geometry.Hidden) = (ImportedGeometryLightingModel.TintAsAmbient, true, true);
                });
            }),
            ("no geometry", static kinds => kinds.Change(kinds.Geometry) with { GeometryFile = string.Empty }, static kinds => kinds.ByHand(kinds.Geometry, static geometry => geometry.Model = null)),
            ("ghost block", static kinds => kinds.Change(kinds.Ghost) with { Settings = new GhostBlockSettings { Floor = s_step, Ceiling = s_step, HasWallHalf = true } }, static kinds =>
            {
                kinds.Rig.Workspace.Undo.Push(new TransformGhostBlockUndoInstance(kinds.Rig.Workspace.Undo, kinds.Ghost));
                kinds.Ghost.SetShape(CreateStep(), CreateStep(), true);
            })
        ];

        (string Name, Func<Kinds, ObjectChange> Change, Action<Kinds> ByHand)[] ownPairs = isTombEngine
            ?
            [
                ("volume", static kinds => kinds.Change(kinds.Volume) with { Settings = new VolumeSettings { EventSet = "Second", IsEnabled = false, DetectsInAdjacentRooms = true } }, static kinds =>
                {
                    kinds.Rig.Workspace.Undo.Push(new ObjectStateUndoInstance(kinds.Rig.Workspace.Undo, kinds.Volume, ObjectStateCaptures.Volume(kinds.Volume)));
                    (kinds.Volume.EventSet, kinds.Volume.Enabled, kinds.Volume.DetectInAdjacentRooms) = (kinds.Level.Settings.VolumeEventSets[1], false, true);
                }),
                ("no event set", static kinds => kinds.Change(kinds.Volume) with { Settings = new VolumeSettings { EventSet = string.Empty } }, static kinds =>
                {
                    kinds.Rig.Workspace.Undo.Push(new ObjectStateUndoInstance(kinds.Rig.Workspace.Undo, kinds.Volume, ObjectStateCaptures.Volume(kinds.Volume)));
                    kinds.Volume.EventSet = null;
                }),
                ("focus of a flyby", static kinds => kinds.Change(kinds.Flyby) with { Settings = new FlybyCameraSettings { Focus = LevelFocus.Back, FocusDistance = 2048, FocusRange = 512, FocusStrength = 0.5f } },
                    static kinds => kinds.ByHand(kinds.Flyby, static flyby => (flyby.DofMode, flyby.DofDistance, flyby.DofRange, flyby.DofStrength) = (DofMode.Back, 2048, 512, 0.5f))),
                ("shadows and pixels", static kinds => kinds.Change(kinds.Geometry) with { Settings = new ImportedGeometrySettings { HasAlphaTest = true } },
                    static kinds => kinds.ByHand(kinds.Geometry, static geometry => geometry.UseAlphaTestInsteadOfAlphaBlend = true))
            ]
            : [("sprite", static kinds => kinds.Change(kinds.Sprite!) with { Slot = new WadSlot(WadObjectKind.SpriteSequence, 1), Settings = new SpriteSettings { Frame = 1 } },
                static kinds => kinds.ByHand(kinds.Sprite!, static sprite => (sprite.Sequence, sprite.Frame) = (1, 1)))];

        foreach ((string name, Func<Kinds, ObjectChange> change, Action<Kinds> byHand) in pairs.Concat(ownPairs))
        {
            if (name == "sprite" && !new Level { Settings = { GameVersion = version } }.Settings.Engine.Objects.HasRoomSprites)
                continue;

            AssertSame(name, version, kinds => kinds.Rig.Apply(change(kinds)), byHand);
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void EveryKindCanBePlacedAndRemoved(TRVersion.Game version)
    {
        using var kinds = new Kinds(version);
        LevelEditRig rig = kinds.Rig;
        ObjectId ghost = ObjectId.CreateNew();
        string before = rig.Save();
        rig.Workspace.Selection.SelectObject(rig.Lamp);

        List<LevelChange> changes =
        [
            kinds.Add(LevelObjectKind.FlybyCamera) with { Settings = new FlybyCameraSettings { Sequence = 1, Number = 2 } },
            kinds.Add(LevelObjectKind.ImportedGeometry) with { GeometryFile = kinds.OtherFile },
            kinds.Add(LevelObjectKind.GhostBlock) with { Id = ghost, Settings = new GhostBlockSettings { Floor = s_step } }
        ];

        if (kinds.Sprite is not null)
            changes.Add(kinds.Add(LevelObjectKind.Sprite) with { Slot = new WadSlot(WadObjectKind.SpriteSequence, 1), Settings = new SpriteSettings { Frame = 1 } });

        LevelEditOutcome outcome = rig.Apply([.. changes]);

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreSame(rig.Lamp, rig.Workspace.Selection.Object, "The selection stays.");

        LevelObject[] added = [.. rig.Extension.Read()!.Objects.Where(instance => outcome.Added.Contains(instance.Id))];
        LevelObject block = added.Single(instance => instance.Id == ghost);

        Assert.AreEqual(changes.Count, added.Length);
        Assert.AreEqual(new SectorArea(kinds.FreeSector.X, kinds.FreeSector.Y, 1, 1), block.Area);
        Assert.AreEqual(s_step, ((GhostBlockSettings)block.Settings!).Floor);
        Assert.AreEqual(2, ((FlybyCameraSettings)added.Single(static instance => instance.Kind == LevelObjectKind.FlybyCamera).Settings!).Number);

        string after = rig.Save();
        LevelEditOutcome removed = rig.Apply([.. outcome.Added.Select(static id => new DeleteObject(id))]);

        Assert.AreEqual(OutcomeKind.Done, removed.Kind, removed.Reason);
        Assert.AreEqual(before, rig.Save());

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(after, rig.Save());
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
        rig.Workspace.Undo.Redo();
        Assert.AreEqual(after, rig.Save());
    }

    [TestMethod]
    public void WhatTheLevelDoesNotHave_IsRefused()
    {
        using var kinds = new Kinds(TRVersion.Game.TR4);
        LevelEditRig rig = kinds.Rig;
        string before = rig.Save();
        rig.Sound.PlayMode = SoundSourcePlayMode.Automatic;

        (string Reason, LevelChange Change)[] wrong =
        [
            ("The settings are for another kind of object.", kinds.Change(rig.Lamp) with { Settings = new CameraSettings() }),
            ("The object has no such value in the engine of the level or with its type: InnerAngle", kinds.Change(rig.Lamp) with { Type = "Point", Settings = new LightSettings { InnerAngle = 1 } }),
            ("The object has no such value in the engine of the level or with its type: CastsShadows", kinds.Change(rig.Lamp) with { Settings = new LightSettings { CastsShadows = true } }),
            ("Intensity has to be from -128 to 128.", kinds.Change(rig.Lamp) with { Settings = new LightSettings { Intensity = float.NaN } }),
            ("There is no LevelLightQuality with the number 9.", kinds.Change(rig.Lamp) with { Settings = new LightSettings { Quality = (LevelLightQuality)9 } }),
            ("There is no type '2' for this kind of object.", kinds.Change(rig.Lamp) with { Type = "2" }),
            ("Only a light can get another type.", kinds.Change(rig.Camera) with { Type = "Point" }),
            ("CodeBits has to be from 0 to 31.", kinds.Change(rig.Wolf) with { Settings = new MoveableSettings { CodeBits = 32 } }),
            ("The object has no such value in the engine of the level or with its type: HasNoReflection", kinds.Change(rig.Wolf) with { Settings = new MoveableSettings { HasNoReflection = true } }),
            ("The object has no Lua properties in the engine of the level.", kinds.Change(rig.Wolf) with { LuaProperties = new Dictionary<string, string?> { ["Speed"] = "1" } }),
            ("MoveTimer has to be from 0 to 31.", kinds.Change(rig.Camera) with { Settings = new CameraSettings { MoveTimer = 32 } }),
            ("The object has no such value in the engine of the level or with its type: Focus", kinds.Change(kinds.Flyby) with { Settings = new FlybyCameraSettings { Focus = LevelFocus.Full } }),
            ("Number has to be from 0 to 255.", kinds.Change(kinds.Flyby) with { Settings = new FlybyCameraSettings { Number = 256 } }),
            ("Strength has to be from 1 to 32.", kinds.Change(kinds.Sink) with { Settings = new SinkSettings { Strength = 0 } }),
            ("The object has no such value in the engine of the level or with its type: HasAlphaTest", kinds.Change(kinds.Geometry) with { Settings = new ImportedGeometrySettings { HasAlphaTest = true } }),
            ("The level has no imported geometry 'C:\\none.obj'.", kinds.Change(kinds.Geometry) with { GeometryFile = "C:\\none.obj" }),
            ("Only an imported geometry shows a model file.", kinds.Change(rig.Lamp) with { GeometryFile = kinds.OtherFile }),
            ("A ghost block has nothing but the shape of its surfaces, and it stays on its sector.", kinds.Change(kinds.Ghost) with { Position = Vector3.Zero }),
            ("A ghost block has no splits and no fold.", kinds.Change(kinds.Ghost) with { Settings = new GhostBlockSettings { Floor = new LevelSurface { Heights = default, Fold = SurfaceFold.SouthWestToNorthEast } } }),
            ("A diagonal wall has the same corner on its floor and its ceiling.", kinds.Change(kinds.Ghost) with { Settings = new GhostBlockSettings { Floor = s_step, HasWallHalf = true } }),
            ("The sector has a ghost block already.", kinds.Add(LevelObjectKind.GhostBlock, s_ghostSector)),
            ("A whole wall takes no ghost block.", kinds.Add(LevelObjectKind.GhostBlock, VectorInt2.Zero)),
            ("The engine of the level has no sprites in rooms.", kinds.Add(LevelObjectKind.Sprite) with { Slot = new WadSlot(WadObjectKind.SpriteSequence, 1) })
        ];

        foreach ((string reason, LevelChange change) in wrong)
        {
            LevelEditOutcome outcome = rig.Apply(change);

            Assert.AreEqual((OutcomeKind.Refused, reason), (outcome.Kind, outcome.Reason));
            Assert.AreEqual(before, rig.Save(), reason);
        }

        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void TheEventSetsAndPicturesOfTheLevel_AreTheOnesThatCount()
    {
        using var kinds = new Kinds(TRVersion.Game.TombEngine);
        kinds.Level.Settings.VolumeEventSets[1].Name = "First";

        Assert.AreEqual("The level has no event set 'Third', or more than one.", kinds.Rig.Apply(kinds.Change(kinds.Volume) with { Settings = new VolumeSettings { EventSet = "Third" } }).Reason);
        Assert.AreEqual(OutcomeKind.Unchanged, kinds.Rig.Apply(kinds.Change(kinds.Volume) with { Settings = new VolumeSettings { EventSet = "First" } }).Kind, "It has this one already.");

        using var old = new Kinds(TRVersion.Game.TR2);

        var sequence = new WadSlot(WadObjectKind.SpriteSequence, 1);

        Assert.AreEqual("The sequence has no picture 2, but 2 from 0.", old.Rig.Apply(old.Change(old.Sprite!) with { Slot = sequence, Settings = new SpriteSettings { Frame = 2 } }).Reason);
        Assert.AreEqual("No wad of the level has something in slot 7.", old.Rig.Apply(old.Change(old.Sprite!) with { Slot = new WadSlot(WadObjectKind.SpriteSequence, 7) }).Reason);

        old.Sprite!.Frame = 5;
        Assert.AreEqual("The sequence has no picture 5, but 2 from 0.", old.Rig.Apply(old.Change(old.Sprite) with { Slot = sequence }).Reason);
    }

    [TestMethod]
    public void LuaProperties_AreWrittenAsThePanelWritesThem()
    {
        using IDisposable catalog = DoorLuaCatalog.Use(DoorLuaCatalog.Speed);
        using var kinds = new Kinds(TRVersion.Game.TombEngine);
        LevelEditRig rig = kinds.Rig;
        rig.Wolf.WadObjectId = new WadMoveableId(DoorSlot);

        Assert.AreEqual(0, rig.Extension.Read()!.Objects.Single(instance => instance.Id == rig.IdOf(rig.Wolf)).LuaProperties!.Count);
        AssertReason("The slot of the object has no Lua property 'Weight'.", "Weight", "1");
        AssertReason("The Lua property 'Speed' cannot have the value: 11", "Speed", "11");
        AssertReason("The Lua property 'Speed' cannot have the value: os.exit()", "Speed", "os.exit()");

        string before = rig.Save();

        Assert.AreEqual(OutcomeKind.Unchanged, Set("Speed", "5").Kind, "The default is no value of its own.");
        Assert.AreEqual(OutcomeKind.Done, Set("Speed", " 7 ").Kind);
        Assert.AreEqual("7", rig.Wolf.LuaProperties.GetValue("Speed"));
        Assert.AreEqual("7", rig.Extension.Read()!.Objects.Single(instance => instance.Id == rig.IdOf(rig.Wolf)).LuaProperties!["Speed"]);

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
        rig.Workspace.Undo.Redo();
        Assert.AreEqual(OutcomeKind.Done, Set("Speed", null).Kind);
        Assert.AreEqual(before, rig.Save());

        LevelEditOutcome Set(string name, string? value)
            => rig.Apply(kinds.Change(rig.Wolf) with { LuaProperties = new Dictionary<string, string?> { [name] = value } });

        void AssertReason(string reason, string name, string value)
            => Assert.AreEqual(reason, Set(name, value).Reason);
    }

    [TestMethod]
    [DataRow(LuaPropertyType.Vec2, "TEN.Vec2( 1.5, -2 )", "TEN.Vec2(1.5,-2)")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,3)", "TEN.Vec3(1,2,3)")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,3) * 2", null)]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,3) + TEN.Vec3(1,2,3)", null)]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3 (1,2,3)", null)]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3x(1,2,3)", null)]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3{1,2,3}", null)]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,3,4)", null)]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,3", null)]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,1e60)", null)]
    [DataRow(LuaPropertyType.Rotation, "TEN.Rotation(0,90,45.5)", "TEN.Rotation(0,90,45.5)")]
    [DataRow(LuaPropertyType.Rotation, "TEN.Rotation(0,90,45):Lerp(1)", null)]
    [DataRow(LuaPropertyType.Color, "TEN.Color(255, 0, 7)", "TEN.Color(255,0,7)")]
    [DataRow(LuaPropertyType.Color, "TEN.Color(256,0,7)", null)]
    [DataRow(LuaPropertyType.Color, "TEN.Color(0.5,0,7)", null)]
    [DataRow(LuaPropertyType.Time, "TEN.Time({1, 2, 3, 4})", "TEN.Time({1,2,3,4})")]
    [DataRow(LuaPropertyType.Time, "TEN.Time({1,2,3.5,4})", null)]
    [DataRow(LuaPropertyType.Time, "TEN.Time(1,2,3,4)", null)]
    [DataRow(LuaPropertyType.String, "\"it\\\"s\"", "\"it\\\"s\"")]
    [DataRow(LuaPropertyType.String, "\"a\" .. os.date() .. \"b\"", null)]
    [DataRow(LuaPropertyType.String, "\"a\\\"", null)]
    [DataRow(LuaPropertyType.String, "\"", null)]
    [DataRow(LuaPropertyType.Bool, "true", "true")]
    [DataRow(LuaPropertyType.Bool, "not true", null)]
    [DataRow(LuaPropertyType.Float, "12.5", "12.5")]
    [DataRow(LuaPropertyType.Float, "12.5 * 2", null)]
    public void ALuaProperty_IsTheValueThatWasGivenOrRefused(LuaPropertyType type, string value, string? written)
    {
        using IDisposable catalog = DoorLuaCatalog.Use(new LuaPropertyDefinition { InternalName = "Value", DisplayName = "Value", Type = type });
        using var kinds = new Kinds(TRVersion.Game.TombEngine);
        LevelEditRig rig = kinds.Rig;
        rig.Wolf.WadObjectId = new WadMoveableId(DoorSlot);
        string before = rig.Save();

        LevelEditOutcome outcome = rig.Apply(kinds.Change(rig.Wolf) with { LuaProperties = new Dictionary<string, string?> { ["Value"] = value } });

        Assert.AreEqual(written, rig.Wolf.LuaProperties.GetValue("Value"));

        if (written is not null)
        {
            Assert.AreEqual(OutcomeKind.Done, outcome.Kind);
            return;
        }

        Assert.AreEqual("The Lua property 'Value' cannot have the value: " + value, outcome.Reason);
        Assert.AreEqual(before, rig.Save());
    }

    // The catalogs do not write every default as the panel does.
    [TestMethod]
    [DataRow(LuaPropertyType.Color, "TEN.Color(0, 0, 0)", "TEN.Color(9,0,0)")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(0.0, 1.50, 0)", "TEN.Vec3(9,0,0)")]
    [DataRow(LuaPropertyType.Float, "1.0", "9")]
    [DataRow(LuaPropertyType.Bool, "True", "false")]
    public void TheDefaultOfALuaProperty_IsNoValueOfItsOwnHoweverItIsWritten(LuaPropertyType type, string unset, string other)
    {
        using IDisposable catalog = DoorLuaCatalog.Use(new LuaPropertyDefinition { InternalName = "Value", DisplayName = "Value", Type = type, DefaultValue = unset });
        using var kinds = new Kinds(TRVersion.Game.TombEngine);
        LevelEditRig rig = kinds.Rig;
        rig.Wolf.WadObjectId = new WadMoveableId(DoorSlot);

        Assert.AreEqual(OutcomeKind.Unchanged, Set(unset).Kind);
        Assert.AreEqual(OutcomeKind.Done, Set(other).Kind);
        Assert.AreEqual(other, rig.Wolf.LuaProperties.GetValue("Value"));
        Assert.AreEqual(OutcomeKind.Done, Set(unset).Kind);
        Assert.IsNull(rig.Wolf.LuaProperties.GetValue("Value"));

        LevelEditOutcome Set(string value)
            => rig.Apply(kinds.Change(rig.Wolf) with { LuaProperties = new Dictionary<string, string?> { ["Value"] = value } });
    }

    [TestMethod]
    public void AGhostBlock_GoesWithTheRoomsOfTheEdit()
    {
        using var kinds = new Kinds(TRVersion.Game.TR4);
        LevelEditRig rig = kinds.Rig;
        RoomId hall = rig.IdOf(rig.Hall);

        // The smaller room would cut it.
        rig.Hall.RemoveObject(kinds.Level, rig.Hall.Triggers.Single());

        string before = rig.Save();
        var smaller = new ResizeRoom(hall, new SectorArea(2, 2, 7, 7));

        // The sector has the number 3, 4 in the smaller room.
        Assert.AreEqual("The sector has a ghost block already.", rig.Apply(smaller, kinds.Add(LevelObjectKind.GhostBlock, s_ghostSector)).Reason);
        Assert.AreEqual("The new size of the room takes the ghost block away.",
            rig.Apply(new ResizeRoom(hall, new SectorArea(0, 0, 5, 5)), kinds.Change(kinds.Ghost) with { Settings = new GhostBlockSettings { Floor = s_step } }).Reason);
        Assert.AreEqual(before, rig.Save());

        LevelEditOutcome outcome = rig.Apply(smaller, new DeleteObject(rig.IdOf(kinds.Ghost)), kinds.Add(LevelObjectKind.GhostBlock, s_ghostSector) with { Settings = new GhostBlockSettings { Ceiling = s_step } });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);

        GhostBlockInstance ghost = rig.Hall.GhostBlocks.Single();

        Assert.AreEqual(new VectorInt2(3, 4), ghost.SectorPosition);
        Assert.AreEqual(DiagonalSplit.XnZp, ghost.Ceiling.DiagonalSplit);

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
    }

    [TestMethod]
    public void TheNumbersOfTheLists_AreThoseOfTheLevel()
    {
        AssertSame<LevelLightQuality, LightQuality>();
        AssertSame<LevelCameraMode, CameraInstanceMode>();
        AssertSame<LevelFocus, DofMode>();
        AssertSame<LevelSoundPlay, SoundSourcePlayMode>("OnlyInFlipRoom", "OnlyInAlternateRoom");
        AssertSame<LevelGeometryLight, ImportedGeometryLightingModel>("None", "NoLighting", "RoomLights", "CalculateFromLightsInRoom", "OwnColor", "TintAsAmbient");

        static void AssertSame<TShown, TOwn>(params string[] others) where TShown : struct, Enum where TOwn : struct, Enum
        {
            foreach (TShown value in Enum.GetValues<TShown>())
            {
                int other = Array.IndexOf(others, value.ToString());

                Assert.AreEqual(Convert.ToInt32(value), Convert.ToInt32(Enum.Parse<TOwn>(other < 0 ? value.ToString() : others[other + 1])), value.ToString());
            }

            Assert.AreEqual(Enum.GetValues<TShown>().Length, Enum.GetValues<TOwn>().Length);
        }
    }

    private static void AssertSame(string name, TRVersion.Game version, Func<Kinds, LevelEditOutcome> edit, Action<Kinds> byHand)
    {
        using var edited = new Kinds(version);
        using var worked = new Kinds(version);
        string before = edited.Rig.Save();
        LevelEditOutcome outcome = edit(edited);

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, $"{name}: {outcome.Reason}");
        byHand(worked);

        string after = edited.Rig.Save();

        Assert.AreNotEqual(before, after, name);
        Assert.AreEqual(worked.Rig.Save(), after, name);

        edited.Rig.Workspace.Undo.Undo();
        Assert.IsFalse(edited.Rig.Workspace.Undo.UndoPossible, name);
        Assert.AreEqual(before, edited.Rig.Save(), name + ", undone");
        edited.Rig.Workspace.Undo.Redo();
        Assert.AreEqual(after, edited.Rig.Save(), name + ", done again");
    }

    private static SectorSurface CreateStep()
    {
        var surface = new SectorSurface { XnZp = 512, XpZp = 512, XpZn = 0, XnZn = 512, DiagonalSplit = DiagonalSplit.XnZp };

        surface.SetStepDiagonal(256, 128);

        return surface;
    }

    /// <summary>A level with an object of each kind that the engine has.</summary>
    private sealed class Kinds : IDisposable
    {
        public Kinds(TRVersion.Game version)
        {
            Rig = new LevelEditRig(version);

            foreach (string file in new[] { "first.obj", OtherFile })
                Level.Settings.ImportedGeometries.Add(CreateGeometry(file));

            Geometry.Model = Level.Settings.ImportedGeometries[0];
            Place(Flyby, Sink, Geometry);
            Ghost.SectorPosition = s_ghostSector;
            Rig.Hall.AddObject(Level, Ghost);

            if (Level.Settings.Engine.Objects.HasVolumes)
            {
                Level.Settings.VolumeEventSets.AddRange([new VolumeEventSet { Name = "First" }, new VolumeEventSet { Name = "Second" }]);
                Volume.EventSet = Level.Settings.VolumeEventSets[0];
                Place(Volume);
            }

            if (Level.Settings.Engine.Objects.HasRoomSprites)
            {
                var wad = new Wad2 { GameVersion = version };
                var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));

                sequence.Sprites.AddRange([new WadSprite { Texture = new WadTexture(ImageC.Red) }, new WadSprite { Texture = new WadTexture(ImageC.Black) }]);
                wad.SpriteSequences.Add(sequence.Id, sequence);
                Level.Settings.Wads.Insert(0, InMemoryWad.Create(wad));
                Sprite = new SpriteInstance();
                Place(Sprite);
            }
        }

        public LevelEditRig Rig { get; }

        public Level Level => Rig.Level;

        // The path need not exist, because the test loads no model.
        public string OtherFile { get; } = Path.Combine(Path.GetTempPath(), "other.obj");

        public VectorInt2 FreeSector { get; } = new(3, 4);

        public FlybyCameraInstance Flyby { get; } = new();

        public SinkInstance Sink { get; } = new();

        public ImportedGeometryInstance Geometry { get; } = new();

        public BoxVolumeInstance Volume { get; } = new();

        public GhostBlockInstance Ghost { get; } = new();

        public SpriteInstance? Sprite { get; }

        public ChangeObject Change(ObjectInstance instance)
            => new(Rig.IdOf(instance));

        public AddObject Add(LevelObjectKind kind, VectorInt2? sector = null)
        {
            VectorInt2 place = sector ?? FreeSector;

            return new AddObject(kind, Rig.IdOf(Rig.Hall), Rig.Hall.WorldPos + new Vector3((place.X + 0.5f) * Level.SectorSizeUnit, 256, (place.Y + 0.5f) * Level.SectorSizeUnit));
        }

        // As a window does it: the state before is the step.
        public void ByHand<T>(T instance, Action<T> set) where T : PositionBasedObjectInstance
        {
            Rig.Workspace.Undo.PushObjectPropertyChanged(instance);
            set(instance);
        }

        public void Dispose()
            => Rig.Dispose();

        private static ImportedGeometry CreateGeometry(string file)
        {
            var geometry = new ImportedGeometry();

            geometry.GetType().GetProperty(nameof(ImportedGeometry.Info))!.SetValue(geometry, ImportedGeometryInfo.Default with { Path = file });

            return geometry;
        }

        private void Place(params PositionBasedObjectInstance[] instances)
        {
            foreach (PositionBasedObjectInstance instance in instances)
            {
                instance.Position = new Vector3(4608, 256, 4608);
                Rig.Hall.AddObject(Level, instance);
            }
        }
    }
}
