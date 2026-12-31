using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using System.Windows;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Tests.Infrastructure;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests;

/// <summary>
/// What the editor copies: the objects, sectors and rooms go to the clipboard as bytes, the only form that a serializer of the system still takes, and come back from them whole, also in
/// another room and in another level, where pasted flyby cameras continue the numbers of their sequence.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ClipboardDataTests
{
    [TestMethod]
    public void CopiedSectorsComeBackFromTheirBytes()
    {
        var room = new Room(new Level(), 6, 6, Vector3.Zero);
        room.Sectors[2, 3].Floor.XnZp = 512;

        SectorsClipboardData copy = ThroughBytes(new SectorsClipboardData(room, new RectangleInt2(2, 3, 3, 3)));

        Assert.AreEqual((2, 1), (copy.Width, copy.Height));
        Assert.AreEqual(room.Sectors[2, 3].Floor, copy.GetSectors([])[0, 0].Floor);
    }

    // Every field is read by reflection, so a new one that the clipboard does not know fails here. The links to portals, triggers and ghost blocks are not copied.
    [TestMethod]
    public void ACopiedSectorHasEveryFieldOfItsShapeAndTheOrderOfItsTextures()
    {
        var level = new Level();
        var texture = new PathTexture(level.Settings, "textures/sector.png");
        var room = new Room(level, 6, 6, Vector3.Zero);
        room.Sectors[2, 3] = SectorFields.CreateFull(texture);

        Sector copy = ThroughBytes(new SectorsClipboardData(room, new RectangleInt2(2, 3, 2, 3))).GetSectors([texture])[0, 0];

        CollectionAssert.AreEqual(SectorFields.Read(room.Sectors[2, 3], links: false).ToList(), SectorFields.Read(copy, links: false).ToList());
    }

    [TestMethod]
    public void BytesThatEndTooEarlyAreNoData()
    {
        byte[] bytes = ClipboardHelper.ToBytes(new SectorsClipboardData(new Room(new Level(), 6, 6, Vector3.Zero), new RectangleInt2(1, 1, 2, 2)));

        Assert.IsNull(ClipboardHelper.FromBytes<SectorsClipboardData>(bytes[..^1]));
        Assert.IsNull(ClipboardHelper.FromBytes<SectorsClipboardData>([]));
    }

    [TestMethod]
    public void TheDataObjectHoldsBytesUnderTheNameOfTheType()
    {
        DataObject dataObject = ClipboardHelper.CreateDataObject(new SectorsClipboardData(new Room(new Level(), 6, 6, Vector3.Zero), new RectangleInt2(1, 1, 2, 1)));

        Assert.IsInstanceOfType(dataObject.GetData(typeof(SectorsClipboardData).FullName!), typeof(byte[]));
        Assert.AreEqual(2, ClipboardHelper.Get<SectorsClipboardData>(dataObject)!.Width);
        Assert.IsNull(ClipboardHelper.Get<ObjectClipboardData>(dataObject));
    }

    [TestMethod]
    public void AFlybyCameraPastedIntoAnotherRoomContinuesItsSequence()
    {
        using Workspace workspace = Workspace.Create();
        Room other = AddRoom(workspace.Level);
        AddFlyby(workspace.Level, workspace.Room, 0);
        FlybyCameraInstance copied = AddFlyby(workspace.Level, workspace.Room, 1);

        workspace.Picks.SelectFlybySequence(copied.Sequence);
        workspace.Selection.SelectObject(copied);
        ObjectClipboardData clipboard = ThroughBytes(workspace.Get<LevelClipboard>().Copy(workspace.Selected<ObjectInstance>()));

        var first = (FlybyCameraInstance)Paste(clipboard, workspace, other);
        var second = (FlybyCameraInstance)Paste(clipboard, workspace, other);

        Assert.AreEqual((copied.Sequence, 2), (first.Sequence, first.Number));
        Assert.AreEqual((copied.Sequence, 3), (second.Sequence, second.Number));
        Assert.AreSame(other, second.Room);
        Assert.AreEqual(1, (int)copied.Number, "The copied camera keeps its number.");
    }

    [TestMethod]
    public void ATriggerWhoseTargetWasDeletedAfterTheCopyIsPastedWithoutATarget()
    {
        using Workspace workspace = Workspace.Create();
        FlybyCameraInstance target = AddFlyby(workspace.Level, workspace.Room, 0);
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.FlyByCamera, Target = target };

        workspace.Room.AddObject(workspace.Level, trigger);
        workspace.Selection.SelectObject(trigger);
        ObjectClipboardData clipboard = ThroughBytes(workspace.Get<LevelClipboard>().Copy(workspace.Selected<ObjectInstance>()));

        _ = workspace.Room.RemoveObject(workspace.Level, target);

        var pasted = workspace.Get<LevelClipboard>().MakeObject(clipboard) as TriggerInstance ?? throw new AssertFailedException("The clipboard holds no trigger.");

        workspace.Get<TriggerPlacing>().Place(workspace.Room, new RectangleInt2(2, 2, 3, 3), [pasted]);

        Assert.AreEqual(TriggerTargetType.FlyByCamera, pasted.TargetType);
        Assert.IsNull(pasted.Target);
        StringAssert.Contains(pasted.ToString(), "<None>");
        CollectionAssert.Contains(workspace.Room.Sectors[2, 2].Triggers, pasted);
    }

    // The numbers that name the objects of a level in a copy mean other objects in another run of the program.
    [TestMethod]
    [DataRow(false, DisplayName = "Pasted in the program that copied it")]
    [DataRow(true, DisplayName = "Pasted in another run of the program")]
    public void ATriggerKeepsItsTargetOnlyInTheProgramThatCopiedIt(bool otherRun)
    {
        using Workspace workspace = Workspace.Create();
        FlybyCameraInstance target = AddFlyby(workspace.Level, workspace.Room, 0);
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.FlyByCamera, Target = target };

        workspace.Room.AddObject(workspace.Level, trigger);
        workspace.Selection.SelectObject(trigger);

        byte[] bytes = ClipboardHelper.ToBytes(workspace.Get<LevelClipboard>().Copy(workspace.Selected<ObjectInstance>()));

        // The number of the run comes last.
        if (otherRun)
            bytes[^1] ^= 1;

        var pasted = (TriggerInstance)workspace.Get<LevelClipboard>().MakeObject(ClipboardHelper.FromBytes<ObjectClipboardData>(bytes)!)!;

        Assert.AreEqual(TriggerTargetType.FlyByCamera, pasted.TargetType);
        Assert.AreSame(otherRun ? null : target, pasted.Target);
    }

    [TestMethod]
    public void AGroupWithFlybyCamerasIsPastedWholeIntoAnotherLevel_InOneUndoStep()
    {
        ObjectClipboardData clipboard;

        using (Workspace source = Workspace.Create())
        {
            FlybyCameraInstance first = AddFlyby(source.Level, source.Room, 4);
            FlybyCameraInstance second = AddFlyby(source.Level, source.Room, 5);
            var light = new LightInstance(LightType.Point) { Position = new Vector3(3072.0f, 512.0f, 3072.0f) };
            source.Room.AddObject(source.Level, light);
            source.Undo.Selection.SelectObjects([light, second, first]);
            clipboard = ThroughBytes(source.Get<LevelClipboard>().Copy(source.Selected<ObjectInstance>()));
        }

        using Workspace target = Workspace.Create();
        Room room = target.Room;
        target.Picks.SelectFlybySequence(3);
        AddFlyby(target.Level, room, 0);

        var group = (ObjectGroup)Paste(clipboard, target, room);

        Assert.AreEqual(3, group.Count());
        Assert.AreEqual(1, group.OfType<LightInstance>().Count());
        CollectionAssert.AreEquivalent(new[] { (3, 1), (3, 2) }, group.OfType<FlybyCameraInstance>().Select(static camera => ((int)camera.Sequence, (int)camera.Number)).ToArray());
        Assert.AreEqual(4, room.Objects.Count);

        target.Undo.Undo();

        Assert.AreEqual(1, room.Objects.Count);
        Assert.IsFalse(target.Undo.UndoPossible);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TRNG, true)]
    public void PastedObjectsAndRooms_GetScriptIdsOnlyWhereTheGameKnowsThem(TRVersion.Game game, bool hasIds)
    {
        ObjectClipboardData camera;
        RoomClipboardData rooms;

        using (Workspace source = Workspace.Create(TRVersion.Game.TRNG))
        {
            source.Selection.SelectObject(AddFlyby(source.Level, source.Room, 0));
            source.Selected<FlybyCameraInstance>().ScriptId = 7;
            camera = ThroughBytes(source.Get<LevelClipboard>().Copy(source.Selected<ObjectInstance>()));
            rooms = ThroughBytes(source.Get<LevelClipboard>().CopyRooms(Vector2.Zero));
        }

        using Workspace target = Workspace.Create(game);

        var pasted = (FlybyCameraInstance)Paste(camera, target, target.Room);

        target.Get<LevelClipboard>().AddRooms(rooms, new VectorInt2(20, 0));

        FlybyCameraInstance inRoom = target.Room.Objects.OfType<FlybyCameraInstance>().Single();

        Assert.AreNotSame(pasted, inRoom);
        Assert.AreEqual((hasIds, hasIds), (pasted.ScriptId is not null, inRoom.ScriptId is not null));
    }

    [TestMethod]
    public void CopiedRoomsComeBackFromTheirBytes()
    {
        RoomClipboardData clipboard;

        using (Workspace source = Workspace.Create())
            clipboard = source.Get<LevelClipboard>().CopyRooms(new Vector2(3, 4));

        RoomClipboardData copy = ThroughBytes(clipboard);

        Assert.AreEqual(new Vector2(3, 4), copy.DropPosition);
        Assert.AreNotEqual(0, copy.ContourLines.Count);
        CollectionAssert.AreEqual(clipboard.ContourLines.ToArray(), copy.ContourLines.ToArray());

        using Workspace target = Workspace.Create();

        target.Get<LevelClipboard>().AddRooms(copy, new VectorInt2(20, 0));

        Assert.AreEqual(2, target.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void RoomsThatAnOlderVersionCopied_TellWhatWasRepairedInThem()
    {
        byte[] bytes;

        using (Workspace source = Workspace.Create())
        {
            Sector sector = source.Room.Sectors[4, 5];
            sector.Type = SectorType.Wall;
            sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
            sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
            source.Room.AddObject(source.Level, new GhostBlockInstance { SectorPosition = new VectorInt2(4, 5), Floor = new SectorSurface { XpZn = Level.FullClickHeight } });
            bytes = ClipboardHelper.ToBytes(source.Get<LevelClipboard>().CopyRooms(Vector2.Zero));
        }

        using (Workspace current = Workspace.Create())
        {
            Assert.IsNull(current.Get<LevelClipboard>().AddRooms(ClipboardHelper.FromBytes<RoomClipboardData>(bytes)!, new VectorInt2(20, 0)));
            Assert.IsTrue(current.Room.Sectors[4, 5].GhostBlock.HasOffsets);
        }

        // An older version does not write the chunk of such a ghost block. Here it has a name that no version knows.
        bytes[bytes.AsSpan().IndexOf("TeGhostDiag"u8)] = (byte)'X';

        using Workspace target = Workspace.Create();
        string? repair = target.Get<LevelClipboard>().AddRooms(ClipboardHelper.FromBytes<RoomClipboardData>(bytes)!, new VectorInt2(20, 0));

        StringAssert.Contains(repair, "ghost blocks on diagonal walls");
        StringAssert.Contains(repair, "[4, 5]");
        Assert.IsFalse(target.Room.Sectors[4, 5].GhostBlock.HasOffsets);
    }

    // The level could be saved after such a paste, and what the newer version copied would be gone.
    [TestMethod]
    public void SectorsWithSomethingThatOnlyANewerVersionKnows_AreRefused()
    {
        using ServiceProvider services = CreateEnglishServices();
        using var workspace = new Workspace(services, Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
        List<NotificationPostedMessage> messages = [];

        workspace.Room.Sectors[2, 2].Looks.AddFaces(CreateAddedFaces());
        workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(4, 4, 4, 4) });

        byte[] bytes = ClipboardHelper.ToBytes(new SectorsClipboardData(workspace.Room, new RectangleInt2(2, 2, 3, 3)));
        var known = ClipboardHelper.FromBytes<SectorsClipboardData>(bytes)!;

        // A flag of the added faces that no version has.
        bytes[bytes.AsSpan().IndexOf("marked.faces"u8) - 5] |= 0x40;

        using (workspace.Hear(message => messages.AddRange(message is NotificationPostedMessage posted ? [posted] : [])))
            Assert.IsTrue(workspace.Get<SectorClipboard>().Paste(ClipboardHelper.FromBytes<SectorsClipboardData>(bytes)!));

        StringAssert.Contains(messages.Single().Text, "newer version of Tomb Editor");
        Assert.IsTrue(workspace.Room.Sectors[4, 4].Looks.AddedFaces.IsEmpty);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Document.HasUnsavedChanges);

        Assert.IsTrue(workspace.Get<SectorClipboard>().Paste(known));
        Assert.AreEqual(CreateAddedFaces(), workspace.Room.Sectors[4, 4].Looks.AddedFaces.Single());
    }

    [TestMethod]
    public void RoomsWithSomethingThatOnlyANewerVersionKnows_TellThatItIsLost()
    {
        byte[] bytes;

        using (Workspace source = Workspace.Create())
        {
            source.Room.Sectors[2, 2].Looks.AddFaces(CreateAddedFaces());
            bytes = ClipboardHelper.ToBytes(source.Get<LevelClipboard>().CopyRooms(Vector2.Zero));
        }

        using ServiceProvider services = CreateEnglishServices();
        using var target = new Workspace(services, Level.CreateSimpleLevel(TRVersion.Game.TombEngine));

        Assert.IsNull(target.Get<LevelClipboard>().AddRooms(ClipboardHelper.FromBytes<RoomClipboardData>(bytes)!, new VectorInt2(20, 0)));
        Assert.AreEqual(CreateAddedFaces(), target.Room.Sectors[2, 2].Looks.AddedFaces.Single());

        bytes[bytes.AsSpan().IndexOf("marked.faces"u8) - 5] |= 0x40;

        StringAssert.Contains(target.Get<LevelClipboard>().AddRooms(ClipboardHelper.FromBytes<RoomClipboardData>(bytes)!, new VectorInt2(40, 0)), "newer version of Tomb Editor");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, 2, 1)]
    [DataRow(TRVersion.Game.TR4, 1, 0)]
    public void VolumesArePastedOnlyWhereTheGameHasThem(TRVersion.Game version, int pastedInGroup, int pastedInRoom)
    {
        using Workspace source = Workspace.Create();
        source.Level.Settings.GameVersion = TRVersion.Game.TombEngine;

        var volume = new BoxVolumeInstance { Position = new Vector3(2048.0f, 512.0f, 2048.0f) };
        source.Room.AddObject(source.Level, volume);
        FlybyCameraInstance camera = AddFlyby(source.Level, source.Room, 0);

        ObjectClipboardData alone = ThroughBytes(source.Get<LevelClipboard>().Copy(volume));
        ObjectClipboardData group = ThroughBytes(source.Get<LevelClipboard>().Copy(new ObjectGroup([volume, camera])));
        RoomClipboardData room = ThroughBytes(new RoomClipboardData(source.Level, [source.Room]));

        using Workspace target = Workspace.Create();
        target.Level.Settings.GameVersion = version;

        Assert.AreEqual(pastedInRoom, target.Get<LevelClipboard>().MakeObject(alone) is null ? 0 : 1);
        ObjectInstance? pasted = target.Get<LevelClipboard>().MakeObject(group);
        Assert.AreEqual(pastedInGroup, pasted is ObjectGroup objects ? objects.Count() : 1);

        target.Get<LevelClipboard>().AddRooms(room, new VectorInt2(20, 0));
        Assert.AreEqual(pastedInRoom, target.Level.ExistingRooms.Sum(static each => each.Volumes.Count()));
        Assert.AreEqual(1, target.Level.ExistingRooms.Sum(static each => each.Objects.OfType<FlybyCameraInstance>().Count()));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, false, true)]
    [DataRow(TRVersion.Game.TombEngine, true, true)]
    [DataRow(TRVersion.Game.TR4, false, false)]
    [DataRow(TRVersion.Game.TR4, true, false)]
    public void AVolumeIsStampedOnlyWhereTheGameHasThem(TRVersion.Game version, bool isInGroup, bool isStamped)
    {
        using Workspace workspace = Workspace.Create();
        var volume = new BoxVolumeInstance { Position = new Vector3(2048.0f, 512.0f, 2048.0f) };
        workspace.Room.AddObject(workspace.Level, volume);
        workspace.Level.Settings.GameVersion = version;

        workspace.Get<ObjectSelectionCommands>().Stamp(isInGroup ? new ObjectGroup(volume) : volume);

        Assert.AreEqual(isStamped, workspace.Modes.Action is EditorActionPlace);
    }

    private static T ThroughBytes<T>(T data) where T : class, IClipboardData<T>
        => ClipboardHelper.FromBytes<T>(ClipboardHelper.ToBytes(data)) ?? throw new InvalidOperationException("The bytes hold no data.");

    private static ServiceProvider CreateEnglishServices()
        => new ServiceCollection().AddSingleton(TestSettings.Create()).AddSingleton<ILocalizationService>(new LocalizationService(AppLocalization.CreateEnglish())).AddTombEditorState().BuildServiceProvider();

    private static AddedFaceGroup CreateAddedFaces() => new("marked.faces", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 1024), new(1024, 0)], [new(0, 1, 2)])
    {
        Name = "Stones",
        Data = new AddedFaceData(1, [7])
    };

    private static ObjectInstance Paste(ObjectClipboardData clipboard, Workspace workspace, Room room)
    {
        ObjectInstance instance = workspace.Get<LevelClipboard>().MakeObject(clipboard) ?? throw new AssertFailedException("The clipboard makes no object.");

        workspace.Get<ObjectPlacement>().Place(instance, room, new VectorInt2(4, 4));

        return instance;
    }

    private static FlybyCameraInstance AddFlyby(Level level, Room room, ushort number)
    {
        var camera = new FlybyCameraInstance { Sequence = 3, Number = number, Position = new Vector3(2048.0f + (number * 256.0f), 512.0f, 2048.0f) };

        room.AddObject(level, camera);

        return camera;
    }

    private static Room AddRoom(Level level)
    {
        var room = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Other") { Position = new VectorInt3(40, 0, 0) };

        level.Rooms[1] = room;

        return room;
    }

    // A texture whose picture has the name of its file, by which the clipboard finds it again, without there being a file.
    private sealed class PathTexture : LevelTexture
    {
        public PathTexture(LevelSettings settings, string path)
            : base(settings, path)
        {
            ImageC image = ImageC.CreateNew(256, 256);
            image.FileName = path;
            Image = image;
        }
    }
}
