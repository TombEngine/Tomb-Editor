using System.Numerics;
using System.Windows;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Undo;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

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
        using Editor editor = UndoTestSupport.CreateEditor();
        Room other = AddRoom(editor.Level);
        AddFlyby(editor.Level, editor.SelectedRoom, 0);
        FlybyCameraInstance copied = AddFlyby(editor.Level, editor.SelectedRoom, 1);

        editor.SelectedFlybySequence = copied.Sequence;
        editor.SelectedObject = copied;
        ObjectClipboardData clipboard = ThroughBytes(editor.Service<LevelClipboard>().Copy(editor.SelectedObject));

        var first = (FlybyCameraInstance)Paste(clipboard, editor, other);
        var second = (FlybyCameraInstance)Paste(clipboard, editor, other);

        Assert.AreEqual((copied.Sequence, 2), (first.Sequence, first.Number));
        Assert.AreEqual((copied.Sequence, 3), (second.Sequence, second.Number));
        Assert.AreSame(other, second.Room);
        Assert.AreEqual(1, (int)copied.Number, "The copied camera keeps its number.");
    }

    [TestMethod]
    public void ATriggerWhoseTargetWasDeletedAfterTheCopyIsPastedWithoutATarget()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        FlybyCameraInstance target = AddFlyby(editor.Level, editor.SelectedRoom, 0);
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.FlyByCamera, Target = target };

        editor.SelectedRoom.AddObject(editor.Level, trigger);
        editor.SelectedObject = trigger;
        ObjectClipboardData clipboard = ThroughBytes(editor.Service<LevelClipboard>().Copy(editor.SelectedObject));

        _ = editor.SelectedRoom.RemoveObject(editor.Level, target);

        var pasted = (TriggerInstance)editor.Service<LevelClipboard>().MakeObject(clipboard);

        editor.Service<TriggerPlacing>().Place(editor.SelectedRoom, new RectangleInt2(2, 2, 3, 3), [pasted]);

        Assert.AreEqual(TriggerTargetType.FlyByCamera, pasted.TargetType);
        Assert.IsNull(pasted.Target);
        StringAssert.Contains(pasted.ToString(), "<None>");
        CollectionAssert.Contains(editor.SelectedRoom.Sectors[2, 2].Triggers, pasted);
    }

    [TestMethod]
    public void AGroupWithFlybyCamerasIsPastedWholeIntoAnotherLevel_InOneUndoStep()
    {
        ObjectClipboardData clipboard;

        using (Editor source = UndoTestSupport.CreateEditor())
        {
            FlybyCameraInstance first = AddFlyby(source.Level, source.SelectedRoom, 4);
            FlybyCameraInstance second = AddFlyby(source.Level, source.SelectedRoom, 5);
            var light = new LightInstance(LightType.Point) { Position = new Vector3(3072.0f, 512.0f, 3072.0f) };
            source.SelectedRoom.AddObject(source.Level, light);
            source.UndoManager.Selection.SelectObjects([light, second, first]);
            clipboard = ThroughBytes(source.Service<LevelClipboard>().Copy(source.SelectedObject));
        }

        using Editor target = UndoTestSupport.CreateEditor();
        Room room = target.SelectedRoom;
        target.SelectedFlybySequence = 3;
        AddFlyby(target.Level, room, 0);

        var group = (ObjectGroup)Paste(clipboard, target, room);

        Assert.AreEqual(3, group.Count());
        Assert.AreEqual(1, group.OfType<LightInstance>().Count());
        CollectionAssert.AreEquivalent(new[] { (3, 1), (3, 2) }, group.OfType<FlybyCameraInstance>().Select(static camera => ((int)camera.Sequence, (int)camera.Number)).ToArray());
        Assert.AreEqual(4, room.Objects.Count);

        target.UndoManager.Undo();

        Assert.AreEqual(1, room.Objects.Count);
        Assert.IsFalse(target.UndoManager.UndoPossible);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TRNG, true)]
    public void PastedObjectsAndRooms_GetScriptIdsOnlyWhereTheGameKnowsThem(TRVersion.Game game, bool hasIds)
    {
        ObjectClipboardData camera;
        RoomClipboardData rooms;

        using (Editor source = UndoTestSupport.CreateEditor(TRVersion.Game.TRNG))
        {
            source.SelectedObject = AddFlyby(source.Level, source.SelectedRoom, 0);
            ((FlybyCameraInstance)source.SelectedObject).ScriptId = 7;
            camera = ThroughBytes(source.Service<LevelClipboard>().Copy(source.SelectedObject));
            rooms = ThroughBytes(source.Service<LevelClipboard>().CopyRooms(Vector2.Zero));
        }

        using Editor target = UndoTestSupport.CreateEditor(game);

        var pasted = (FlybyCameraInstance)Paste(camera, target, target.SelectedRoom);

        target.Service<LevelClipboard>().AddRooms(rooms, new VectorInt2(20, 0));

        FlybyCameraInstance inRoom = target.SelectedRoom.Objects.OfType<FlybyCameraInstance>().Single();

        Assert.AreNotSame(pasted, inRoom);
        Assert.AreEqual((hasIds, hasIds), (pasted.ScriptId is not null, inRoom.ScriptId is not null));
    }

    [TestMethod]
    public void CopiedRoomsComeBackFromTheirBytes()
    {
        RoomClipboardData clipboard;

        using (Editor source = UndoTestSupport.CreateEditor())
            clipboard = source.Service<LevelClipboard>().CopyRooms(new Vector2(3, 4));

        RoomClipboardData copy = ThroughBytes(clipboard);

        Assert.AreEqual(new Vector2(3, 4), copy.DropPosition);
        Assert.AreNotEqual(0, copy.ContourLines.Count);
        CollectionAssert.AreEqual(clipboard.ContourLines.ToArray(), copy.ContourLines.ToArray());

        using Editor target = UndoTestSupport.CreateEditor();

        target.Service<LevelClipboard>().AddRooms(copy, new VectorInt2(20, 0));

        Assert.AreEqual(2, target.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void RoomsThatAnOlderVersionCopied_TellWhatWasRepairedInThem()
    {
        byte[] bytes;

        using (Editor source = UndoTestSupport.CreateEditor())
        {
            Sector sector = source.SelectedRoom.Sectors[4, 5];
            sector.Type = SectorType.Wall;
            sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
            sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
            source.SelectedRoom.AddObject(source.Level, new GhostBlockInstance { SectorPosition = new VectorInt2(4, 5), Floor = new SectorSurface { XpZn = Level.FullClickHeight } });
            bytes = ClipboardHelper.ToBytes(source.Service<LevelClipboard>().CopyRooms(Vector2.Zero));
        }

        using (Editor current = UndoTestSupport.CreateEditor())
        {
            Assert.IsNull(current.Service<LevelClipboard>().AddRooms(ClipboardHelper.FromBytes<RoomClipboardData>(bytes)!, new VectorInt2(20, 0)));
            Assert.IsTrue(current.SelectedRoom.Sectors[4, 5].GhostBlock.HasOffsets);
        }

        // An older version does not write the chunk of such a ghost block. Here it has a name that no version knows.
        bytes[bytes.AsSpan().IndexOf("TeGhostDiag"u8)] = (byte)'X';

        using Editor target = UndoTestSupport.CreateEditor();
        string? repair = target.Service<LevelClipboard>().AddRooms(ClipboardHelper.FromBytes<RoomClipboardData>(bytes)!, new VectorInt2(20, 0));

        StringAssert.Contains(repair, "ghost blocks on diagonal walls");
        StringAssert.Contains(repair, "[4, 5]");
        Assert.IsFalse(target.SelectedRoom.Sectors[4, 5].GhostBlock.HasOffsets);
    }

    private static T ThroughBytes<T>(T data) where T : class, IClipboardData<T>
        => ClipboardHelper.FromBytes<T>(ClipboardHelper.ToBytes(data)) ?? throw new InvalidOperationException("The bytes hold no data.");

    private static ObjectInstance Paste(ObjectClipboardData clipboard, Editor editor, Room room)
    {
        ObjectInstance instance = editor.Service<LevelClipboard>().MakeObject(clipboard);

        editor.Service<ObjectPlacement>().Place(instance, room, new VectorInt2(4, 4));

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
}
