using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.LevelFiles;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The level that extensions read, its notices, and the selection that they read and change.
/// </summary>
[TestClass]
public sealed class OpenLevelTests
{
    [TestMethod]
    public void AnExtensionReadsRoomsObjectsAndFiles()
    {
        using var rig = new Rig();
        Room hall = rig.Hall;
        Room flipped = AddRoom(rig.Level, 3, "Hall, flooded");

        hall.Position = new VectorInt3(4, -512, 6);
        hall.Properties.Tags = ["water", "start"];
        hall.AlternateRoom = flipped;
        flipped.AlternateBaseRoom = hall;
        hall.AlternateGroup = flipped.AlternateGroup = 2;

        var wolf = new MoveableInstance { WadObjectId = new WadMoveableId(35), Position = new Vector3(1536, 256, 2560), RotationY = 90, Ocb = 7, LuaName = "wolf_1" };
        var lamp = new LightInstance(LightType.Spot) { Position = new Vector3(1024), Color = new Vector3(1, 0.5f, 0) };
        var trigger = new TriggerInstance(new RectangleInt2(1, 2, 3, 2)) { TriggerType = TriggerType.Switch, TargetType = TriggerTargetType.Object, Target = wolf };

        hall.AddObject(rig.Level, wolf);
        hall.AddObject(rig.Level, lamp);
        hall.AddObject(rig.Level, trigger);
        rig.Level.Settings.Textures.Add(new LevelTexture(rig.Level.Settings, Path.Combine(Path.GetTempPath(), "No such file.png")));
        rig.Level.Settings.SkyTextureFilePath = Path.Combine(Path.GetTempPath(), "Sky.bmp");

        LevelContent content = rig.Extension.Read()!;

        Assert.IsNull(content.FileName);
        Assert.AreEqual("TR4", content.Engine);
        Assert.IsFalse(content.HasUnsavedChanges);
        Assert.AreEqual(rig.Extension.Revision, content.Revision);

        CollectionAssert.AreEqual(new[] { 0, 3 }, content.Rooms.Select(static room => room.Number).ToArray());
        LevelRoom room = content.Rooms[0];
        Assert.AreEqual((hall.Name, new Vector3(4096, -512, 6144), hall.NumXSectors, hall.NumZSectors), (room.Name, room.Position, room.Width, room.Length));
        CollectionAssert.AreEqual(new[] { "water", "start" }, room.Tags.ToArray());
        Assert.AreEqual((2, content.Rooms[1].Id, false), (room.FlipMap, room.FlipRoom, room.IsFlipped));
        Assert.AreEqual((2, room.Id, true), (content.Rooms[1].FlipMap, content.Rooms[1].FlipRoom, content.Rooms[1].IsFlipped));

        LevelObject read = content.Objects.Single(static instance => instance.Kind == LevelObjectKind.Moveable);
        Assert.AreEqual((room.Id, new Vector3(5632, -256, 8704), 90.0f, 7, "wolf_1"), (read.Room, read.Position, read.RotationY, read.Ocb, read.LuaName));
        Assert.AreEqual(new WadSlot(WadObjectKind.Moveable, 35), read.Slot);
        Assert.IsNull(read.Area);
        Assert.IsNull(read.Scale);

        LevelObject light = content.Objects.Single(static instance => instance.Kind == LevelObjectKind.Light);
        Assert.AreEqual(("Spot", new Vector3(1, 0.5f, 0)), (light.Type, light.Color));
        Assert.IsNull(light.Slot);
        Assert.IsNull(light.LuaName);

        LevelObject pressed = content.Objects.Single(static instance => instance.Kind == LevelObjectKind.Trigger);
        Assert.AreEqual(("Switch", read.Id, new SectorArea(1, 2, 3, 1)), (pressed.Type, pressed.TargetObject, pressed.Area));
        Assert.IsNull(pressed.Position);

        CollectionAssert.AreEqual(new[] { LevelFileKind.Texture, LevelFileKind.Sky }, content.Files.Select(static file => file.Kind).ToArray());
        Assert.IsNotNull(content.Files[0].Problem);
        Assert.IsNull(content.Files[1].Problem);
    }

    [TestMethod]
    public void AWadTellsItsEngine_OnceItIsLoaded()
    {
        using var rig = new Rig();
        LevelSettings settings = rig.Level.Settings;
        var loaded = new ReferencedWad(settings, Path.Combine(Path.GetTempPath(), "te-loaded.wad2"));

        typeof(ReferencedWad).GetProperty(nameof(ReferencedWad.Wad))!.SetValue(loaded, new Wad2 { GameVersion = TRVersion.Game.TombEngine });
        settings.Wads.AddRange([loaded, new ReferencedWad(settings, Path.Combine(Path.GetTempPath(), "te-gone.wad2")), new ReferencedWad()]);
        settings.SkyTextureFilePath = "Sky.pc";

        CollectionAssert.AreEqual(
            new[] { ("te-loaded.wad2", "TombEngine"), ("te-gone.wad2", null), ("Sky.pc", null) },
            rig.Extension.Read()!.Files.Select(static file => (Path.GetFileName(file.FileName), file.Engine)).ToArray());
    }

    [TestMethod]
    public void AnExtensionReadsTheSectorsOfTheRoomsItAsksFor()
    {
        using var rig = new Rig();
        var texture = new LevelTexture(rig.Level.Settings, Path.Combine(Path.GetTempPath(), "Sand.png"));

        typeof(Texture).GetProperty(nameof(Texture.Image))!.SetValue(texture, ImageC.CreateNew(64, 32));
        rig.Level.Settings.Textures.Add(texture);

        PickedTexture tile = PickedTexture.FromRectangle(texture.Path, 16, 8, 32, 16);
        rig.Hall.Sectors[2, 3].Floor.SetHeight(512);
        rig.Hall.Sectors[2, 3].SetFaceTexture(SectorFace.Floor, TextureAreas.FromRectangle(texture, new Rectangle2(16, 8, 48, 24), 0, false, BlendMode.Normal, false));
        rig.Hall.Rebuild(relight: false);

        LevelContent content = rig.Extension.Read()!;
        LevelFile file = content.Files.Single();
        RoomSectors sectors = rig.Extension.ReadSectors(content.Rooms[0].Id)!;

        Assert.AreEqual((64, 32), (file.Width, file.Height));
        Assert.AreEqual((content.Rooms[0].Id, content.Revision, rig.Hall.NumXSectors, rig.Hall.NumZSectors), (sectors.Room, sectors.Revision, sectors.Width, sectors.Length));
        Assert.AreEqual((2, 3, new CornerHeights(512)), (sectors[2, 3].X, sectors[2, 3].Z, sectors[2, 3].Floor.Heights));
        Assert.AreEqual(new FaceTexture(LevelFace.Floor, tile) { IsFitted = true }, sectors[2, 3].Faces.Single(static face => face.Face == LevelFace.Floor));

        // What was read stays as it was.
        rig.Hall.Sectors[2, 3].Floor.SetHeight(0);
        Assert.AreEqual(512, sectors[2, 3].Floor.Heights.Highest);

        rig.Level.Rooms[0] = null;
        Assert.IsNull(rig.Extension.ReadSectors(content.Rooms[0].Id));
    }

    [TestMethod]
    public void WhatTheTypeOrTheEngineDoesNotHave_IsReadAsNull()
    {
        using var rig = new Rig();
        var wolf = new MoveableInstance { WadObjectId = new WadMoveableId(35), CodeBits = 5, ClearBody = true };

        wolf.LuaProperties.SetValue("health", "7");
        rig.Hall.AddObject(rig.Level, wolf);
        rig.Hall.AddObject(rig.Level, new LightInstance(LightType.Point) { Intensity = 2, OuterRange = 7 });
        rig.Hall.AddObject(rig.Level, new LightInstance(LightType.Spot) { InnerAngle = 11 });
        rig.Hall.AddObject(rig.Level, new FlybyCameraInstance { Sequence = 3, Fov = 70 });
        rig.Hall.AddObject(rig.Level, new SinkInstance { Strength = 4 });

        ObjectSettings?[] old = Read();
        Assert.AreEqual(new MoveableSettings { CodeBits = 5, IsInvisible = false, ClearsBody = true }, old[0]);
        Assert.AreEqual((2.0f, 7.0f, null), (((LightSettings)old[1]!).Intensity, ((LightSettings)old[1]!).OuterRange, ((LightSettings)old[1]!).InnerAngle));
        Assert.AreEqual(11.0f, ((LightSettings)old[2]!).InnerAngle);
        Assert.AreEqual((3, 70.0f, null, null), (((FlybyCameraSettings)old[3]!).Sequence, ((FlybyCameraSettings)old[3]!).FieldOfView, ((FlybyCameraSettings)old[3]!).Focus, ((FlybyCameraSettings)old[3]!).FocusDistance));
        Assert.AreEqual(new SinkSettings { Strength = 5 }, old[4]);
        Assert.IsNull(rig.Extension.Read()!.Objects[0].LuaProperties);

        rig.Level.Settings.GameVersion = TRVersion.Game.TombEngine;

        ObjectSettings?[] now = Read();
        Assert.AreEqual(new MoveableSettings { CodeBits = 5, IsInvisible = false, HasNoReflection = true }, now[0]);
        Assert.IsNotNull(((FlybyCameraSettings)now[3]!).Focus);
        Assert.AreEqual("7", rig.Extension.Read()!.Objects[0].LuaProperties!["health"]);

        ObjectSettings?[] Read()
            => [.. rig.Extension.Read()!.Objects.Select(static instance => instance.Settings)];
    }

    [TestMethod]
    public void AnExtensionReadsWhatOnlyOneKindOfObjectHas()
    {
        using var rig = new Rig();

        rig.Hall.AddObject(rig.Level, new MemoInstance { Text = "The key is here." });
        rig.Hall.AddObject(rig.Level, new SoundSourceInstance { SoundId = 12 });
        rig.Hall.AddObject(rig.Level, new SoundSourceInstance());
        rig.Hall.AddObject(rig.Level, new BoxVolumeInstance());
        rig.Hall.AddObject(rig.Level, new SphereVolumeInstance());

        CollectionAssert.AreEqual(
            new (string?, int?, string?)[] { ("The key is here.", null, null), (null, 12, null), (null, null, null), (null, null, "Box"), (null, null, "Sphere") },
            rig.Extension.Read()!.Objects.Select(static instance => (instance.Text, instance.Sound, instance.Type)).ToArray());
    }

    [TestMethod]
    public void EveryKindOfObjectHasAName()
    {
        Type[] kinds = [.. typeof(ObjectInstance).Assembly.GetTypes().Where(static type => type.IsSubclassOf(typeof(ObjectInstance)) && !type.IsAbstract && type != typeof(ObjectGroup))];

        foreach (Type kind in kinds)
        {
            var instance = (ObjectInstance)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(kind);

            Assert.AreNotEqual(LevelObjectKind.Other, LevelReader.GetKind(instance), kind.Name);
        }

        Assert.IsTrue(kinds.Length > 10);
    }

    [TestMethod]
    public void AnIdStaysWithItsObject_AlsoAfterADeleteThatIsUndone()
    {
        using var rig = new Rig();
        var first = new MemoInstance();
        var second = new MemoInstance();

        rig.Hall.AddObject(rig.Level, first);
        ObjectId id = rig.Extension.Read()!.Objects.Single().Id;

        rig.Hall.RemoveObject(rig.Level, first);
        rig.Hall.AddObject(rig.Level, second);
        Assert.AreNotEqual(id, rig.Extension.Read()!.Objects.Single().Id);
        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectObjects([id]), "The object is not in the level now.");

        rig.Hall.AddObject(rig.Level, first);
        rig.Selection.SelectObjects([id]);
        Assert.AreSame(first, rig.Selected.Object);
    }

    [TestMethod]
    public void EachChangeCounts_AndIsTold()
    {
        using var rig = new Rig();
        long revision = rig.Extension.Revision;

        rig.Document.MarkChanged();
        rig.Document.Announce(new RoomPropertiesChangedMessage(rig.Hall));
        Assert.AreEqual(revision + 2, rig.Extension.Revision);
        Assert.IsTrue(rig.Extension.Read()!.HasUnsavedChanges);

        rig.Document.MarkSaved();
        Assert.AreEqual(revision + 2, rig.Extension.Revision);
        Assert.AreEqual("Changed, Changed", rig.Heard);

        rig.Messenger.Send<LevelSavedMessage>();

        Level next = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        rig.Messenger.Send(new LevelOpenedMessage(rig.Level, [], rig.Sessions.Open(next)));

        Assert.AreEqual("Changed, Changed, Saved, Opened, Selected", rig.Heard);
        Assert.AreEqual(revision + 3, rig.Extension.Revision);
        Assert.AreEqual("TombEngine", rig.Extension.Read()!.Engine);
    }

    [TestMethod]
    public void ALevelHasAFileName_WhenItWasReadFromThatFileOrSavedToIt()
    {
        using var rig = new Rig();
        string file = typeof(OpenLevelTests).Assembly.Location;

        // An import names the file beside the old one, which can hold another level.
        rig.Level.Settings.LevelFilePath = file;
        Assert.AreEqual((null, null), (rig.Extension.FileName, rig.Extension.Read()!.FileName));

        rig.Level.KnownFile = DiskFileStamp.Read(file);
        Assert.AreEqual((file, file), (rig.Extension.FileName, rig.Extension.Read()!.FileName));
    }

    [TestMethod]
    public void AnExtensionReadsWhatWasFoundWhenTheLevelWasOpened()
    {
        using var rig = new Rig();

        Assert.IsNull(rig.Extension.Read().LoadReport, "A new level was read from no file.");

        rig.Level.LoadWarnings = [];
        Assert.AreEqual((false, false, null, 0), Describe(rig.Extension.Read().LoadReport!));

        rig.Level.LoadWarnings = ["A trigger was left out."];
        rig.Level.RepairMessage = "A ghost block was flat.";
        rig.Level.HasDamagedData = rig.Level.Settings.HasUnknownData = true;
        Assert.AreEqual((true, true, "A ghost block was flat.", 1), Describe(rig.Extension.Read().LoadReport!));
        Assert.AreEqual("A trigger was left out.", rig.Extension.Read().LoadReport!.Warnings.Single());

        static (bool, bool, string?, int) Describe(LevelLoadReport report)
            => (report.IsFromNewerVersion, report.IsDamaged, report.Repairs, report.Warnings.Count);
    }

    [TestMethod]
    public void AnExtensionLearnsWhetherSomethingElseChangedTheFile()
    {
        using var rig = new Rig();
        using var nothingOpen = new Rig(isOpen: false);
        string folder = Directory.CreateTempSubdirectory("te-file-state-").FullName;

        try
        {
            string file = Path.Combine(folder, "level.prj2");
            string other = Path.Combine(folder, "other.prj2");

            File.WriteAllText(file, "as it was saved");
            File.WriteAllText(other, "the work of the user");
            Assert.AreEqual((null, null), (ReadState(rig), ReadState(nothingOpen)));

            // An import names the file beside the old one, which can hold another level.
            rig.Level.Settings.LevelFilePath = file;
            Assert.IsNull(ReadState(rig));

            rig.Level.KnownFile = DiskFileStamp.Read(file);
            Assert.AreEqual(LevelFileState.Unchanged, ReadState(rig));

            File.WriteAllText(file, "as something else wrote it");
            Assert.AreEqual(LevelFileState.Changed, ReadState(rig));

            rig.Level.KnownFile = DiskFileStamp.Read(file);
            rig.Level.Settings.LevelFilePath = other;
            Assert.AreEqual(LevelFileState.Changed, ReadState(rig), "As after another file was chosen in the level settings.");

            rig.Level.Settings.LevelFilePath = file;
            File.Delete(file);
            Assert.AreEqual(LevelFileState.Missing, ReadState(rig));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        static LevelFileState? ReadState(Rig rig)
            => rig.Extension.ReadFileStateAsync().GetAwaiter().GetResult();
    }

    [TestMethod]
    public async Task AnExtensionLearnsWhetherAnotherWindowHasALevelOpen()
    {
        using var rig = new Rig();
        using var otherWindow = new OpenLevelMark();
        string file = Path.Combine(Path.GetTempPath(), "te-open-" + Guid.NewGuid().ToString("N"), "level.prj2");

        rig.Mark.Set(file);
        Assert.IsFalse(await rig.Extension.IsOpenElsewhereAsync(file));

        otherWindow.Set(file);
        Assert.IsTrue(await rig.Extension.IsOpenElsewhereAsync(file));
        Assert.IsFalse(await rig.Extension.IsOpenElsewhereAsync(Path.ChangeExtension(file, ".other.prj2")));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => rig.Extension.IsOpenElsewhereAsync("level.prj2"));
    }

    [TestMethod]
    public void WhatChangedSinceARevision_IsNamed()
    {
        using var rig = new Rig();
        var ids = rig.Ids;
        Room other = AddRoom(rig.Level, 1, "Other");
        var memo = new MemoInstance();
        long start = rig.Extension.Revision;

        // A room comes with its objects.
        other.AddObject(rig.Level, memo);
        rig.Document.AnnounceRoomListChange();
        AssertChanges(start, LevelParts.RoomList | LevelParts.Objects, [other], [memo]);
        start = rig.Extension.Revision;

        AssertChanges(start, LevelParts.None, [], []);
        rig.Document.AnnounceRoomGeometryChange(rig.Hall);

        long geometry = rig.Extension.Revision;

        rig.Document.AnnounceObjectChange(memo, ObjectChangeType.Change);
        AssertChanges(start, LevelParts.RoomGeometry | LevelParts.Objects, [rig.Hall], [memo]);
        AssertChanges(geometry, LevelParts.Objects, [], [memo]);

        long before = rig.Extension.Revision;

        rig.Level.Rooms[1] = null!;
        rig.Level.Rooms[5] = other;
        rig.Document.AnnounceRoomListChange();
        AssertChanges(before, LevelParts.RoomList, [other], []);
        before = rig.Extension.Revision;
        other.Position += new VectorInt3(1, 0, 0);
        rig.Document.AnnounceRoomPositionChange(other);
        AssertChanges(before, LevelParts.RoomSettings | LevelParts.Objects, [other], [memo]);
        before = rig.Extension.Revision;
        rig.Document.MarkChanged();
        AssertChanges(before, LevelParts.Settings, [], []);

        // What goes with something else has no message of its own.
        before = rig.Extension.Revision;
        other.RemoveObject(rig.Level, memo);
        rig.Document.AnnounceRoomSectorPropertiesChange(rig.Hall);
        AssertChanges(before, LevelParts.SectorFlags | LevelParts.Objects, [rig.Hall], [memo]);

        // Also when it came after the last look.
        rig.Hall.AddObject(rig.Level, memo);
        rig.Document.AnnounceObjectChange(memo, ObjectChangeType.Add);
        before = rig.Extension.Revision;
        rig.Hall.RemoveObject(rig.Level, memo);
        rig.Document.AnnounceRoomSectorPropertiesChange(rig.Hall);
        AssertChanges(before, LevelParts.SectorFlags | LevelParts.Objects, [rig.Hall], [memo]);

        // Another engine has other values for everything.
        before = rig.Extension.Revision;
        other.AddObject(rig.Level, memo);
        rig.Level.Settings.GameVersion = TRVersion.Game.TombEngine;
        rig.Document.Announce(new GameVersionChangedMessage());
        AssertChanges(before, LevelParts.Settings | LevelParts.Objects, [.. rig.Level.ExistingRooms], [.. rig.Level.GetAllObjects()]);

        Assert.IsNull(rig.Extension.GetChangesSinceAsync(rig.Extension.Revision + 1).Result);
        before = rig.Extension.Revision;
        rig.Messenger.Send(new LevelOpenedMessage(rig.Level, [], rig.Sessions.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4))));
        Assert.IsNull(rig.Extension.GetChangesSinceAsync(before).Result, "Another level has nothing of the one before.");
        Assert.AreEqual(LevelParts.None, rig.Extension.GetChangesSinceAsync(rig.Extension.Revision).Result!.Parts);

        void AssertChanges(long since, LevelParts parts, Room[] rooms, ObjectInstance[] objects)
        {
            LevelChanges changes = rig.Extension.GetChangesSinceAsync(since).Result!;

            Assert.AreEqual((rig.Extension.Revision, parts), (changes.Revision, changes.Parts));
            CollectionAssert.AreEquivalent(rooms.Select(ids.GetId).ToArray(), changes.Rooms.ToArray());
            CollectionAssert.AreEquivalent(objects.Select(ids.GetId).ToArray(), changes.Objects.ToArray());
        }
    }

    [TestMethod]
    public void EveryKindOfChange_BelongsToAPart()
    {
        // These are the settings of the level; a new kind has to be put somewhere before it is left there.
        Type[] settings = [typeof(GameVersionChangedMessage), typeof(MergedStaticsChangedMessage)];
        Type[] kinds = [.. typeof(ILevelChange).Assembly.GetTypes().Where(static type => type.IsClass && type.IsAssignableTo(typeof(ILevelChange)))];

        Assert.IsTrue(kinds.Length > 15);

        foreach (Type kind in kinds)
        {
            var change = (ILevelChange)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(kind);

            Assert.AreEqual(settings.Contains(kind), LevelChangeLog.GetPart(change) == LevelParts.Settings, kind.Name);
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheRooms_AreInTheOrderOfTheBuild(TRVersion.Game version)
    {
        Level level = Level.CreateSimpleLevel(version);
        var ids = new LevelIds();

        level.Settings.RearrangeVerticalRooms = true;

        for (int i = 1; i < 300; i++)
            level.Rooms[i + 5] = new Room(level, 3, 3, Vector3.One, "Room " + (i + 5));

        AssertOrder(level.ExistingRooms);

        // The compiler for the old engines gives the rooms at portals in floors and ceilings the low numbers.
        Room lower = level.Rooms[303];
        Room upper = level.Rooms[304];

        upper.Position = lower.Position + new VectorInt3(0, lower.GetHighestCorner(), 0);
        lower.AddObject(level, new PortalInstance(new RectangleInt2(1, 1, 1, 1), PortalDirection.Ceiling, upper));

        AssertOrder(version is not TRVersion.Game.TombEngine ? [lower, upper, .. level.ExistingRooms.Except([lower, upper])] : level.ExistingRooms);

        void AssertOrder(IEnumerable<Room> rooms)
            => CollectionAssert.AreEqual(rooms.Select(ids.GetId).ToArray(), new LevelReader(ids).Read(level, false, 0).CompiledRooms.ToArray());
    }

    [TestMethod]
    public void AnExtensionReadsAndChangesTheSelection()
    {
        using var rig = new Rig();
        Room attic = AddRoom(rig.Level, 1, "Attic");
        var memo = new MemoInstance();
        var other = new MemoInstance();

        attic.AddObject(rig.Level, memo);
        attic.AddObject(rig.Level, other);
        rig.Selected.SelectRooms([rig.Hall]);

        LevelContent content = rig.Extension.Read()!;
        RoomId hall = content.Rooms[0].Id;

        CollectionAssert.AreEqual(new[] { hall }, rig.Selection.Rooms.ToArray());
        Assert.AreEqual(0, rig.Selection.Objects.Count + rig.Selection.Sectors.Count);

        SectorArea[] corner = [new(1, 1, 2, 1), new(1, 2, 1, 3)];
        rig.Selection.SelectSectors(corner);
        CollectionAssert.AreEqual(corner, rig.Selection.Sectors.ToArray());
        Assert.AreEqual(5, rig.Selected.Sectors.Region.Count);
        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectSectors([new(1, 1, int.MaxValue, 1)]));
        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectSectors([new(1, 1, 0, 1)]));

        ObjectId[] objects = [.. content.Objects.Select(static instance => instance.Id)];
        rig.Selection.SelectObjects(objects);
        Assert.AreSame(attic, rig.Selected.Room, "The objects are in a room that was not selected.");
        CollectionAssert.AreEqual(objects, rig.Selection.Objects.ToArray());
        Assert.AreEqual(0, rig.Selection.Sectors.Count);

        rig.Selection.SelectObjects([]);
        Assert.IsNull(rig.Selected.Object);

        rig.Selection.SelectRooms([hall, content.Rooms[1].Id]);
        CollectionAssert.AreEqual(new[] { rig.Hall, attic }, rig.Selected.Rooms.ToArray());
        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectRooms([]));
        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectRooms([hall, hall]));
        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectRooms([new RoomId(-1)]));
        StringAssert.EndsWith(rig.Heard, "Selected");
    }

    [TestMethod]
    public void AnExtensionReadsWhatWasSelectedLast_AndHearsOfIt()
    {
        using var rig = new Rig();
        var memo = new MemoInstance();
        var sectors = new SectorSelection { Region = new TombLib.RectangleInt2(1, 1, 2, 2) };

        rig.Hall.AddObject(rig.Level, memo);
        rig.Selected.SelectRooms([rig.Hall]);
        Assert.AreEqual(LevelSelectionKind.None, rig.Selection.LastSelected);

        rig.Selected.SelectSectors(sectors);
        Assert.AreEqual(LevelSelectionKind.Sectors, rig.Selection.LastSelected);
        rig.Selected.SelectObject(memo);
        Assert.AreEqual(LevelSelectionKind.Objects, rig.Selection.LastSelected);

        // Nothing but the order is another one then.
        string heard = rig.Heard;
        rig.Selected.SelectSectors(sectors);
        Assert.AreEqual(LevelSelectionKind.Sectors, rig.Selection.LastSelected);
        Assert.AreEqual(heard + ", Selected", rig.Heard);

        rig.Selected.ClearSectors();
        Assert.AreEqual(LevelSelectionKind.Objects, rig.Selection.LastSelected, "The object is still selected.");
        rig.Selected.SelectSectors(sectors);
        rig.Selected.SelectObject(memo);
        rig.Selected.SelectObject(null);
        Assert.AreEqual(LevelSelectionKind.Sectors, rig.Selection.LastSelected, "The sectors are still selected.");
        rig.Selected.ClearSectors();
        Assert.AreEqual(LevelSelectionKind.None, rig.Selection.LastSelected);
    }

    [TestMethod]
    public void AnExtensionReadsTheObjectsThatItAsksFor()
    {
        using var rig = new Rig();
        Room attic = AddRoom(rig.Level, 1, "Attic");
        var memo = new MemoInstance { Text = "First" };
        var other = new MemoInstance { Text = "Second" };
        var trigger = new TriggerInstance(new TombLib.RectangleInt2(1, 1, 1, 1));

        rig.Hall.AddObject(rig.Level, memo);
        attic.AddObject(rig.Level, other);
        attic.AddObject(rig.Level, trigger);

        LevelContent content = rig.Extension.Read()!;
        LevelObjects read = Read(trigger, memo);

        CollectionAssert.AreEqual(new[] { rig.Ids.GetId(memo), rig.Ids.GetId(trigger) }, read.Objects.Select(static instance => instance.Id).ToArray());
        Assert.AreEqual((content.Revision, "First"), (read.Revision, read.Objects[0].Text));
        Assert.AreEqual(0, Read().Objects.Count);

        rig.Hall.RemoveObject(rig.Level, memo);
        rig.Document.AnnounceObjectChange(memo, ObjectChangeType.Remove, rig.Hall);
        Assert.AreEqual(0, Read(memo).Objects.Count);
        Assert.IsTrue(rig.Extension.GetChangesSinceAsync(read.Revision).Result!.Objects.Contains(rig.Ids.GetId(memo)), "The revision is one to ask with.");

        LevelObjects Read(params ObjectInstance[] objects)
            => rig.Extension.ReadObjectsAsync([.. objects.Select(rig.Ids.GetId)]).Result!;
    }

    [TestMethod]
    public void AnExtensionSelectsHalves_WhereASurfaceHasThem()
    {
        using var rig = new Rig();

        rig.Hall.Sectors[2, 3].Floor.DiagonalSplit = DiagonalSplit.XnZn;
        rig.Hall.Sectors[4, 3].Ceiling.DiagonalSplit = DiagonalSplit.XpZn;
        rig.Selected.SelectRooms([rig.Hall]);

        HalfSector[] halves = [new(2, 3, LevelFace.FloorHalf(SectorCorner.NorthEast)), new(4, 3, LevelFace.CeilingHalf(SectorCorner.SouthEast))];

        rig.Selection.SelectSectors([new(5, 5, 2, 2)], halves);
        CollectionAssert.AreEqual(halves, rig.Selection.Halves.ToArray());
        CollectionAssert.AreEqual(new SectorArea[] { new(2, 3, 1, 1), new(4, 3, 1, 1), new(5, 5, 2, 2) }, rig.Selection.Sectors.ToArray());
        Assert.AreEqual(SectorPart.Half(SectorEdge.XpZp, SectorVerticalPart.QA), rig.Selected.Sectors.Region.PartAt(2, 3));
        Assert.AreEqual(SectorPart.Half(SectorEdge.XpZn, SectorVerticalPart.WS), rig.Selected.Sectors.Region.PartAt(4, 3));

        HalfSector[] wrong =
        [
            new(2, 3, LevelFace.FloorHalf(SectorCorner.NorthWest)), new(2, 3, LevelFace.CeilingHalf(SectorCorner.NorthEast)), new(3, 3, LevelFace.FloorHalf(SectorCorner.NorthEast)), new(2, 3, LevelFace.Floor),
            new(2, 3, LevelFace.Wall(SectorSide.North, WallPart.Middle)), new(-1, 3, LevelFace.FloorHalf(SectorCorner.NorthEast)), new(2, 500, LevelFace.FloorHalf(SectorCorner.NorthEast))
        ];

        foreach (HalfSector half in wrong)
            Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectSectors([], [half]), half.ToString());

        CollectionAssert.AreEqual(halves, rig.Selection.Halves.ToArray(), "Nothing changed.");

        rig.Hall.Sectors[4, 3].Ceiling.DiagonalSplit = DiagonalSplit.None;
        Assert.AreEqual(halves[0], rig.Selection.Halves.Single(), "A half that is gone reads as the whole sector.");

        rig.Selection.SelectSectors([], [halves[0], halves[0] with { Face = LevelFace.FloorHalf(SectorCorner.SouthWest) }]);
        Assert.AreEqual((0, new SectorArea(2, 3, 1, 1)), (rig.Selection.Halves.Count, rig.Selection.Sectors.Single()), "Both halves are the sector.");

        rig.Selection.SelectSectors([new(2, 3, 1, 1)], [halves[0]]);
        Assert.AreEqual(0, rig.Selection.Halves.Count);
    }

    // Rooms whose light waits are read as the lighting mode shows them, and go on waiting.
    [TestMethod]
    public void OutsideTheLightingMode_ADrawnRoomHasTheLightOfThatMode()
    {
        using var rig = new Rig();
        Room beside = rig.Level.Rooms[1] = new Room(rig.Level, 20, 20, new Vector3(0.1f, 0.2f, 0.3f), "Beside") { Position = rig.Hall.Position + new VectorInt3(18, 0, 0) };
        var relit = new List<Room>();
        var texture = new BlankTexture(rig.Level.Settings);
        var tile = new TextureArea { Texture = texture, TexCoord0 = new Vector2(0, 64), TexCoord1 = Vector2.Zero, TexCoord2 = new Vector2(64, 0), TexCoord3 = new Vector2(64) };

        rig.Level.Settings.Textures.Add(texture);
        rig.Hall.AddObject(rig.Level, new PortalInstance(new RectangleInt2(19, 3, 19, 6), PortalDirection.WallPositiveX, beside));

        // The compiled level has light only where a face has a texture.
        foreach (Room room in rig.Level.ExistingRooms)
        {
            foreach (Sector sector in room.Sectors)
                sector.SetFaceTexture(SectorFace.Floor, tile);

            room.Rebuild(relight: true);
        }

        Vector3[][] before = ReadAll();

        rig.Hall.AddObject(rig.Level, new LightInstance(LightType.Point) { Position = new Vector3(18 * 1024, 1024, 5 * 1024), Intensity = 1, InnerRange = 1, OuterRange = 8 });
        rig.Lighting.UpdateRoom(rig.Hall);
        rig.Messenger.Register<List<Room>, RoomsRelitMessage>(relit, static (rooms, message) => rooms.AddRange(message.Rooms));

        Vector3[] held = [.. rig.Hall.Drawn.Colors];
        Vector3[][] read = ReadAll();

        Assert.IsFalse(before[0].SequenceEqual(read[0]));
        Assert.IsFalse(before[1].SequenceEqual(read[1]), "The room beyond the portal has the light of the first one there.");
        CollectionAssert.AreEqual(held, rig.Hall.Drawn.Colors.ToArray());
        Assert.AreEqual((true, 0), (rig.Hall.PendingRelight, relit.Count));

        rig.Modes.SwitchMode(EditorMode.Lighting);

        Vector3[][] shown = ReadAll();

        Assert.AreEqual((false, 1), (rig.Hall.PendingRelight, relit.Count));
        CollectionAssert.AreEqual(shown[0], read[0]);
        CollectionAssert.AreEqual(shown[1], read[1]);

        Vector3[][] ReadAll()
            => [.. rig.Extension.Read()!.Rooms.Select(room => rig.Extension.ReadDrawnAsync(room.Id).Result!.Faces.SelectMany(static face => face.Corners).Select(static corner => corner.Light).ToArray())];
    }

    [TestMethod]
    public void WithoutALevel_ThereIsNothingToRead()
    {
        using var rig = new Rig(isOpen: false);

        Assert.IsNull(rig.Extension.Read());
        Assert.IsNull(rig.Extension.ReadSectors(new RoomId(1)));
        Assert.IsNull(rig.Extension.ReadObjectsAsync([new ObjectId(1)]).Result);
        Assert.AreEqual(LevelSelectionKind.None, rig.Selection.LastSelected);
        Assert.AreEqual(0, rig.Selection.Rooms.Count + rig.Selection.Objects.Count + rig.Selection.Sectors.Count);
        Assert.ThrowsException<InvalidOperationException>(() => rig.Selection.SelectObjects([]));
    }

    private static Room AddRoom(Level level, int number, string name)
        => level.Rooms[number] = new Room(level, 6, 8, Vector3.One, name);

    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settings = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _services;
        private readonly OpenLevelInfo _extension;
        private readonly LevelSelection _selection;
        private readonly List<string> _heard = [];

        public Rig(bool isOpen = true)
        {
            _services = new ServiceCollection().AddSingleton(_settings.Settings).AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport()
                .AddTombEditorLighting().AddTombEditorDocuments().BuildServiceProvider();
            Sessions = _services.GetRequiredService<ILevelSessionHost>();
            Messenger = _services.GetRequiredService<IMessenger>();
            Level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

            if (isOpen)
                Sessions.Open(Level);

            LevelIds ids = Ids;
            var notices = new ExtensionNotices(new SilentMessages());
            _extension = new OpenLevelInfo(Sessions, _services.GetRequiredService<ICurrent<ILevelDocument>>(), new LevelReader(ids), new SectorReader(ids), new DrawnRoomReader(ids),
                _services.GetRequiredService<ICurrent<ILevelLighting>>(), Messenger, ids, notices, mark: Mark);
            Extension.Opened += _ => Hear("Opened");
            Extension.Changed += _ => Hear("Changed");
            Extension.Saved += _ => Hear("Saved");
            _selection = new LevelSelection(Sessions, _services.GetRequiredService<ICurrent<ISelectionService>>(), ids, Messenger, notices);
            _selection.Changed += _ => Hear("Selected");

            Task Hear(string what)
            {
                _heard.Add(what);

                return Task.CompletedTask;
            }
        }

        public LevelIds Ids { get; } = new();

        public OpenLevelMark Mark { get; } = new();

        public ILevelSessionHost Sessions { get; }

        public IMessenger Messenger { get; }

        public Level Level { get; }

        public Room Hall => Level.Rooms[0];

        public ILevelDocument Document => _services.GetRequiredService<ICurrent<ILevelDocument>>().Value;

        public ISelectionService Selected => _services.GetRequiredService<ICurrent<ISelectionService>>().Value;

        public ILevelLighting Lighting => _services.GetRequiredService<ICurrent<ILevelLighting>>().Value;

        public IModeService Modes => _services.GetRequiredService<IModeService>();

        // As an extension gets it.
        public IOpenLevel Extension => _extension.For("test");

        public ILevelSelection Selection => _selection;

        public string Heard => string.Join(", ", _heard);

        public void Dispose()
        {
            _selection.Dispose();
            _extension.Dispose();
            Mark.Dispose();
            _services.Dispose();
            _settings.Dispose();
        }
    }

    private sealed class BlankTexture : LevelTexture
    {
        public BlankTexture(LevelSettings settings)
            : base(settings, "Blank.png")
        {
            Image = ImageC.CreateNew(64, 64);
            LoadException = null;
        }
    }

    private sealed class SilentMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
