using System.Numerics;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// A piece of a level goes through a file and into a level as a copy and a paste of the user do.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelPiecesTests
{
    private static readonly VectorInt2 s_sector = new(4, 5);
    private readonly string _texture = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");

    [TestInitialize]
    public void CreateTexture()
        => ImageC.CreateNew(64, 64).SaveToFile(_texture);

    [TestCleanup]
    public void DeleteTexture()
        => System.IO.File.Delete(_texture);

    [TestMethod]
    [DataRow(false, DisplayName = "One object")]
    [DataRow(true, DisplayName = "Several objects")]
    public void Objects_ComeInAsPastedOnesDo_AndOneUndoTakesThemAway(bool several)
    {
        using var rig = new LevelEditRig();
        using var byHand = new LevelEditRig();
        string before = rig.Save();
        ObjectInstance[] copied = several ? [rig.Tree, rig.Lamp, rig.Memo] : [rig.Wolf];
        LevelPiece piece = ThroughFile(Pieces(rig).CopyObjectsAsync([.. copied.Select(rig.IdOf)]).Result);

        Assert.AreEqual(before, rig.Save(), "A copy changes nothing.");
        Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);

        LevelEditOutcome outcome = rig.Apply(new AddPiece(piece, rig.IdOf(rig.Attic), s_sector.X, s_sector.Y));

        PasteByHand(byHand, byHand.Attic, several ? new ObjectGroup([byHand.Tree, byHand.Lamp, byHand.Memo]) : byHand.Wolf);

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        AssertStep(rig, before, byHand.Save());
        CollectionAssert.AreEquivalent(rig.Attic.AnyObjects.Select(rig.IdOf).ToArray(), outcome.Added.ToArray());
        Assert.AreEqual(copied.Length, outcome.Added.Count);

        PositionBasedObjectInstance first = rig.Attic.AnyObjects.OfType<PositionBasedObjectInstance>().First(instance => rig.IdOf(instance) == outcome.Added[0]);

        Assert.AreEqual(rig.Attic.GetFloorMidpointPosition(s_sector.X, s_sector.Y), first.Position);
    }

    [TestMethod]
    public void Sectors_ComeInAsPastedOnesDo_AndOneUndoTakesThemAway()
    {
        using var rig = new LevelEditRig();
        using var byHand = new LevelEditRig();

        // The level file knows the selected room too, and only a paste by hand needs one.
        foreach (LevelEditRig each in new[] { rig, byHand })
        {
            Shape(each);
            each.Workspace.Selection.SelectRooms([each.Attic]);
        }

        string before = rig.Save();
        LevelPiece piece = ThroughFile(Pieces(rig).CopySectorsAsync(rig.IdOf(rig.Hall), new SectorArea(2, 3, 3, 2)).Result);

        Assert.AreEqual(before, rig.Save(), "A copy changes nothing.");
        Assert.AreEqual((3, 2), (piece.Width, piece.Length));
        CollectionAssert.AreEqual(new[] { _texture }, piece.Needs.Textures.ToArray());
        Assert.AreEqual(0, Pieces(rig).FindMissingAsync(piece).Result.Textures.Count);

        // The last column would be the outer wall of the room.
        LevelEditOutcome outcome = rig.Apply(new AddPiece(piece, rig.IdOf(rig.Attic), 5, 4));

        byHand.Workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(5, 4, 5, 4) });
        Assert.IsTrue(byHand.Workspace.Get<SectorClipboard>().Paste(new SectorsClipboardData(byHand.Hall, new RectangleInt2(2, 3, 4, 4))));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(512, rig.Attic.Sectors[5, 4].Floor.XnZn);
        AssertStep(rig, before, byHand.Save());
    }

    [TestMethod]
    public void AnotherLevel_IsToldWhatItLacks_AndGetsTheRest()
    {
        using var source = new LevelEditRig();

        Shape(source);

        LevelPiece objects = ThroughFile(Pieces(source).CopyObjectsAsync([source.IdOf(source.Wolf), source.IdOf(source.Tree), source.IdOf(source.Memo)]).Result);
        LevelPiece sectors = ThroughFile(Pieces(source).CopySectorsAsync(source.IdOf(source.Hall), new SectorArea(2, 3, 2, 2)).Result);
        var level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

        level.Rooms[1] = new Room(level, 8, 10, Vector3.One, "Attic") { Position = new VectorInt3(20, 512, 7) };

        using var target = new LevelEditRig(level);
        ILevelPieces pieces = Pieces(target);

        Assert.AreEqual("TR4", objects.Engine);
        CollectionAssert.AreEquivalent(new[] { new WadSlot(WadObjectKind.Moveable, LevelEditRig.WolfSlot), new WadSlot(WadObjectKind.Static, LevelEditRig.TreeSlot) }, objects.Needs.Slots.ToArray());
        CollectionAssert.AreEquivalent(objects.Needs.Slots.ToArray(), pieces.FindMissingAsync(objects).Result.Slots.ToArray());
        CollectionAssert.AreEqual(new[] { _texture }, pieces.FindMissingAsync(sectors).Result.Textures.ToArray());
        Assert.AreEqual(0, Pieces(source).FindMissingAsync(objects).Result.Slots.Count);

        Assert.AreEqual(3, target.Apply(new AddPiece(objects, target.IdOf(target.Hall), 3, 3)).Added.Count);
        Assert.AreEqual(OutcomeKind.Done, target.Apply(new AddPiece(sectors, target.IdOf(target.Hall), 6, 6)).Kind);
        Assert.AreEqual(512, target.Hall.Sectors[6, 6].Floor.XnZn);
        Assert.AreEqual(0, target.Level.Settings.Textures.Count);
    }

    [TestMethod]
    public void APieceThatCannotBePlaced_IsRefused_AndNothingChanges()
    {
        using var modern = new LevelEditRig(TRVersion.Game.TombEngine);
        var volume = new BoxVolumeInstance { Position = new Vector3(2000.0f, 0.0f, 2000.0f) };

        modern.Hall.AddObject(modern.Level, volume);

        LevelPiece onlyVolume = Pieces(modern).CopyObjectsAsync([modern.IdOf(volume)]).Result;
        using var rig = new LevelEditRig();
        LevelPiece memo = Pieces(rig).CopyObjectsAsync([rig.IdOf(rig.Memo)]).Result;
        LevelPiece wolf = Pieces(rig).CopyObjectsAsync([rig.IdOf(rig.Wolf)]).Result;
        LevelPiece sectors = Pieces(rig).CopySectorsAsync(rig.IdOf(rig.Hall), new SectorArea(1, 1, 2, 2)).Result;
        RoomId hall = rig.IdOf(rig.Hall);

        rig.Apply(new AddFlipRoom(rig.IdOf(rig.Attic), 1));

        RoomId flipped = rig.IdOf(rig.Attic.AlternateRoom!);
        string before = rig.Save();
        long revision = rig.Extension.Revision;
        int selected = rig.Workspace.Selection.Rooms.Count;

        foreach (LevelChange[] changes in new LevelChange[][]
        {
            [new AddPiece(onlyVolume, hall, 2, 2)],
            [new AddPiece(memo, hall, -1, 2)],
            [new AddPiece(memo, hall, 2, 5000)],
            [new AddPiece(memo, new RoomId(-1), 2, 2)],
            [new AddPiece(wolf, flipped, 2, 2)],
            [new AddPiece(sectors, hall, rig.Hall.NumXSectors - 1, 2)],
            [new AddPiece(memo, hall, 2, 2), new AddPiece(memo, hall, 3, 3)],
            [new ChangeRoom(hall) { Name = "Other" }, new AddPiece(memo, hall, 2, 2)]
        })
        {
            LevelEditOutcome outcome = rig.Apply(changes);

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible), (outcome.Kind, outcome.Refusal), changes[^1].ToString());
            Assert.IsFalse(string.IsNullOrEmpty(outcome.Reason));
        }

        Assert.AreEqual(before, rig.Save());
        Assert.AreEqual(revision, rig.Extension.Revision);
        Assert.AreEqual(selected, rig.Workspace.Selection.Rooms.Count);
    }

    [TestMethod]
    public void WhatCannotBeInAPiece_IsRefused()
    {
        using var rig = new LevelEditRig();
        ILevelPieces pieces = Pieces(rig);
        ObjectId trigger = rig.IdOf(rig.Hall.AnyObjects.OfType<TriggerInstance>().First());
        var other = new MemoInstance();

        rig.Attic.AddObject(rig.Level, other);

        foreach (ObjectId[] wrong in new ObjectId[][] { [], [new ObjectId(-1)], [trigger], [rig.IdOf(rig.Memo), rig.IdOf(other)] })
            Assert.ThrowsException<ArgumentException>(() => pieces.CopyObjectsAsync(wrong).GetAwaiter().GetResult());

        foreach (SectorArea wrong in new[] { new SectorArea(-1, 0, 1, 1), new SectorArea(0, 0, 0, 1), new SectorArea(1, 1, int.MaxValue, 1), new SectorArea(0, int.MaxValue, 1, 1) })
            Assert.ThrowsException<ArgumentException>(() => pieces.CopySectorsAsync(rig.IdOf(rig.Hall), wrong).GetAwaiter().GetResult());

        Assert.ThrowsException<ArgumentException>(() => pieces.CopySectorsAsync(new RoomId(-1), new SectorArea(1, 1, 1, 1)).GetAwaiter().GetResult());
    }

    [TestMethod]
    public void BytesThatAreNoWholePiece_AreRefused()
    {
        using var rig = new LevelEditRig();
        byte[] data = Pieces(rig).CopyObjectsAsync([rig.IdOf(rig.Memo)]).Result.Data.ToArray();

        for (int length = 0; length < data.Length; length++)
            Assert.ThrowsException<FormatException>(() => LevelPiece.Read(data.AsMemory(0, length)), $"{length} bytes.");

        for (int i = 0; i < data.Length; i++)
        {
            byte[] damaged = [.. data];

            damaged[i] ^= 0x41;
            Assert.ThrowsException<FormatException>(() => LevelPiece.Read(damaged), $"Byte {i}.");
        }

        Assert.ThrowsException<FormatException>(() => LevelPiece.Read((byte[])[.. data, 0]));
        CollectionAssert.AreEqual(data, LevelPiece.Read(data).Data.ToArray());
    }

    [TestMethod]
    public void PiecesOfAGroup_AreOneUndoStep_ThatTheExtensionTakesBack()
    {
        using var rig = new LevelEditRig();
        string before = rig.Save();
        LevelPiece piece = Pieces(rig).CopyObjectsAsync([rig.IdOf(rig.Tree)]).Result;

        rig.Edits.RunGroupAsync("Row of trees", async () =>
        {
            for (int x = 1; x < 5; x++)
                Assert.AreEqual(OutcomeKind.Done, (await rig.Edits.ApplyAsync(new LevelEdit("Tree", [new AddPiece(piece, rig.IdOf(rig.Attic), x, 2)]))).Kind);
        }).GetAwaiter().GetResult();

        Assert.AreEqual(4, rig.Attic.AnyObjects.Count());
        Assert.AreEqual(5, rig.Level.GetAllObjects().OfType<StaticInstance>().Count());
        Assert.AreEqual(1, rig.Level.GetAllObjects().OfType<StaticInstance>().Count(static tree => tree.LuaName == "tree"), "A name is given once.");
        Assert.AreEqual(OutcomeKind.Done, rig.Edits.UndoOwnAsync().Result.Kind);
        Assert.AreEqual(before, rig.Save());
    }

    private static ILevelPieces Pieces(LevelEditRig rig)
        => rig.Services.GetForExtension<ILevelPieces>();

    private static LevelPiece ThroughFile(LevelPiece piece)
        => LevelPiece.Read(piece.Data.ToArray());

    private static void AssertStep(LevelEditRig rig, string before, string byHand)
    {
        Assert.AreEqual(byHand, rig.Save(), "The same work by hand.");
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save(), "The undo.");
        rig.Workspace.Undo.Redo();
        Assert.AreEqual(byHand, rig.Save(), "The redo.");
    }

    // What a paste of the clipboard does after it has read it.
    private static void PasteByHand(LevelEditRig rig, Room room, ObjectInstance copied)
    {
        LevelClipboard clipboard = rig.Workspace.Get<LevelClipboard>();
        ObjectClipboardData data = clipboard.Copy(copied);

        using IDisposable? step = rig.Workspace.Undo.BeginObjectStep();

        rig.Workspace.Get<ObjectPlacement>().Place(clipboard.MakeObject(data)!, room, s_sector);
    }

    // A raised and painted floor.
    private void Shape(LevelEditRig rig)
    {
        var texture = new LevelTexture(rig.Level.Settings, _texture);

        rig.Level.Settings.Textures.Add(texture);

        Sector sector = rig.Hall.Sectors[2, 3];

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            sector.Floor.SetHeight(corner, 512);

        sector.SetFaceTexture(SectorFace.Floor, new TextureArea { Texture = texture, TexCoord1 = new Vector2(64.0f, 0.0f), TexCoord2 = new Vector2(64.0f, 64.0f), TexCoord3 = new Vector2(0.0f, 64.0f), TexCoord0 = Vector2.Zero });

        // A face without a texture can still have the area of one.
        sector.SetFaceTexture(SectorFace.Ceiling, new TextureArea { TexCoord1 = Vector2.UnitX, TexCoord2 = Vector2.One, TexCoord3 = Vector2.UnitY });
        rig.Hall.BuildGeometry();
    }
}
