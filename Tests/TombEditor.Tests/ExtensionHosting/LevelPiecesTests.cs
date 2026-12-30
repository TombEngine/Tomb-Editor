using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombLib;
using TombLib.Extensions;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.IO;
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
    private string _folder = string.Empty;
    private string _texture = string.Empty;

    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestInitialize]
    public void CreateFiles()
    {
        _folder = Directory.CreateTempSubdirectory("levelpieces").FullName;
        _texture = PathOf("texture.png");
        ImageC.CreateNew(64, 64).SaveToFile(_texture);

        // Two levels of other folders, each with files of the same names.
        foreach ((string folder, int size) in new[] { ("One", 1), ("Two", 5) })
        {
            Directory.CreateDirectory(PathOf(folder));
            ImageC.CreateNew(64 * size, 64).SaveToFile(PathOf(Path.Combine(folder, "floor.png")));
            ImageC.CreateNew(64, 64).SaveToFile(PathOf(Path.Combine(folder, "stone.png")));
            File.WriteAllText(PathOf(Path.Combine(folder, "stone.mtl")), "newmtl Stone\nmap_Kd stone.png\n");
            File.WriteAllText(PathOf(Path.Combine(folder, "stone.obj")), $"mtllib stone.mtl\no Triangle\nusemtl Stone\nv 0 0 0\nv {size} 0 0\nv 0 {size} 0\nvt 0 0\nvt 1 0\nvt 0 1\nf 1/1 2/2 3/3\n");
        }
    }

    [TestCleanup]
    public void DeleteFiles()
        => Directory.Delete(_folder, true);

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
    public void Sectors_BringTheirAddedFaces_ButNotThoseOfALaterVersion()
    {
        using var rig = new LevelEditRig();
        var texture = new LevelTexture(rig.Level.Settings, _texture);
        var area = new TextureArea { Texture = texture, TexCoord1 = new Vector2(64.0f, 0.0f), TexCoord2 = new Vector2(64.0f, 64.0f), TexCoord3 = new Vector2(64.0f, 64.0f) };
        var faces = new AddedFaceGroup("marked.faces", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 1024), new(1024, 0)], [new(0, 1, 2)], [area]);

        rig.Level.Settings.Textures.Add(texture);
        rig.Hall.Sectors[2, 3].Looks.AddFaces(faces);

        LevelPiece piece = Pieces(rig).CopySectorsAsync(rig.IdOf(rig.Hall), new SectorArea(2, 3, 1, 1)).Result;

        CollectionAssert.AreEqual(new[] { _texture }, piece.Needs.Textures.ToArray());

        // A flag of the added faces that no version has, behind a checksum that fits.
        byte[] later = piece.Data.ToArray();
        int checksum = Enumerable.Range(0, 64).First(start => SHA256.HashData(later.AsSpan(start + SHA256.HashSizeInBytes)).AsSpan().SequenceEqual(later.AsSpan(start, SHA256.HashSizeInBytes)));

        later[later.AsSpan().IndexOf("marked.faces"u8) - 5] |= 0x40;
        SHA256.HashData(later.AsSpan(checksum + SHA256.HashSizeInBytes), later.AsSpan(checksum));

        string before = rig.Save();
        LevelEditOutcome refused = rig.Apply(new AddPiece(LevelPiece.Read(later), rig.IdOf(rig.Attic), 3, 3));

        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible), (refused.Kind, refused.Refusal));
        StringAssert.Contains(refused.Reason, "newer version of Tomb Editor");
        Assert.AreEqual(before, rig.Save());

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new AddPiece(piece, rig.IdOf(rig.Attic), 3, 3)).Kind);
        Assert.AreEqual(faces, rig.Attic.Sectors[3, 3].Looks.AddedFaces.Single());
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

        LevelEditOutcome flip = rig.Apply(new AddFlipRoom(rig.IdOf(rig.Attic), 1));

        Assert.AreEqual(OutcomeKind.Done, flip.Kind, flip.Reason);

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
    [DataRow(false, false, DisplayName = "A piece, and the other folder has no such file")]
    [DataRow(false, true, DisplayName = "A piece, and the other folder has another file of the name")]
    [DataRow(true, false, DisplayName = "By hand, and the other folder has no such file")]
    [DataRow(true, true, DisplayName = "By hand, and the other folder has another file of the name")]
    public void AModel_StaysWithItsObject_InALevelOfAnotherFolder(bool byHand, bool hasOther)
    {
        using LevelEditRig source = CreateRig("One");
        using LevelEditRig target = CreateRig("Two");
        ImportedGeometryInstance copied = AddModel(source);

        if (hasOther)
            AddModel(target);
        else
            File.Delete(PathOf("Two/stone.obj"));

        string before = target.Save();

        // The second one finds the model that came with the first one.
        for (int i = 0; i < 2; i++)
        {
            if (byHand)
            {
                ObjectClipboardData data = source.Workspace.Get<LevelClipboard>().Copy(copied);

                using IDisposable? step = target.Workspace.Undo.BeginObjectStep();

                target.Workspace.Get<ObjectPlacement>().Place(target.Workspace.Get<LevelClipboard>().MakeObject(data)!, target.Attic, s_sector);
            }
            else
            {
                LevelPiece piece = ThroughFile(Pieces(source).CopyObjectsAsync([source.IdOf(copied)]).Result);

                Assert.AreEqual(0, Pieces(target).FindMissingAsync(piece).Result.Models.Count);

                LevelEditOutcome outcome = target.Apply(new AddPiece(piece, target.IdOf(target.Attic), s_sector.X, s_sector.Y));

                Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
            }
        }

        ImportedGeometry model = target.Attic.Objects.OfType<ImportedGeometryInstance>().Select(static instance => instance.Model).Distinct(ReferenceEqualityComparer.Instance).Cast<ImportedGeometry>().Single();

        Assert.AreEqual(hasOther ? 2 : 1, target.Level.Settings.ImportedGeometries.Count);
        AssertIsOfLevel(target, model);
        AssertFile(target, model, "One/stone.obj");
        target.Workspace.Undo.Undo();
        target.Workspace.Undo.Undo();
        Assert.AreEqual(before, target.Save());
    }

    // Each variable that a path can have, with a file that lies in the folder it means.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AModel_KeepsItsPath_InItsLevelAndInAnotherOneOfTheGame(bool sameLevel)
    {
        string besideEditor = "levelpieces" + Guid.NewGuid().ToString("N");
        string besideEditorPath = Path.Combine(new LevelSettings().GetVariable(VariableType.EditorDirectory), besideEditor);

        try
        {
            CopyFiles(PathOf("Game"));
            CopyFiles(PathOf("Game/Scripts"));
            CopyFiles(PathOf("Engine TombEngine"));
            CopyFiles(PathOf("Name level"));
            CopyFiles(besideEditorPath);

            foreach (string folder in new[] { "$(GameDirectory)", "$(ScriptDirectory)", PathOf("Engine $(EngineVersion)"), PathOf("Engine $(SoundEngineVersion)"), PathOf("Name $(LevelName)"), Path.Combine("$(EditorDirectory)", besideEditor) })
            {
                foreach (string way in new[] { "a piece", "the menu", "the key" })
                    AssertKeepsPath(Path.Combine(folder, "stone.obj"), sameLevel, way);
            }

            if (sameLevel)
                AssertKeepsPath(Stored("stone.obj"), sameLevel, "a piece");
        }
        finally
        {
            if (Directory.Exists(besideEditorPath))
                Directory.Delete(besideEditorPath, true);
        }

        void CopyFiles(string folder)
        {
            Directory.CreateDirectory(folder);

            foreach (string file in Directory.GetFiles(PathOf("One")))
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
        }
    }

    private void AssertKeepsPath(string path, bool sameLevel, string way)
    {
        string what = $"{path} by {way}";

        using LevelEditRig source = CreateRig("One");
        using LevelEditRig other = CreateRig("Two");
        LevelEditRig target = sameLevel ? source : other;

        source.Level.Settings.GameDirectory = PathOf("Game");
        other.Level.Settings.GameDirectory = LevelSettings.VariableCreate(VariableType.LevelDirectory) + "/../Game";

        ImportedGeometryInstance copied = AddModel(source, path);

        Assert.IsNull(copied.Model.LoadException, what);

        // The other level gets the model with the first object, and has it for the second one.
        for (int i = 0; i < 2; i++)
            Paste(source, copied, target, way);

        ImportedGeometry model = target.Level.Settings.ImportedGeometries.Single();
        ImportedGeometryInstance[] pasted = [.. target.Attic.Objects.OfType<ImportedGeometryInstance>()];

        Assert.AreEqual(2, pasted.Length, what);
        Assert.IsTrue(Array.TrueForAll(pasted, instance => ReferenceEquals(model, instance.Model)), what);
        Assert.IsTrue(!sameLevel || ReferenceEquals(model, copied.Model), what);
        Assert.AreEqual(path, model.Info.Path);
        Assert.IsNull(model.LoadException, what);

        using var file = new MemoryStream(Convert.FromHexString(target.Save()));
        Level opened = Prj2Loader.LoadFromPrj2(target.Level.Settings.LevelFilePath, file, null, default, new Prj2Loader.Settings());

        Assert.AreEqual(path, opened.Settings.ImportedGeometries.Single().Info.Path);
        Assert.IsNull(opened.Settings.ImportedGeometries[0].LoadException, what);
        Assert.AreEqual(2, opened.Rooms[1].Objects.OfType<ImportedGeometryInstance>().Count(instance => ReferenceEquals(instance.Model, opened.Settings.ImportedGeometries[0])), what);
    }

    [TestMethod]
    [DataRow("$(GameDirectory)")]
    [DataRow("$(EngineVersion)")]
    public void AModelOfACopyOfAnOlderVersion_KeepsItsPath(string variable)
    {
        const string OldFolder = @"$(EditorDirectory)\Game";

        using var source = new LevelEditRig(TRVersion.Game.TR4);
        using LevelEditRig target = CreateRig("Two");
        string path = Path.Combine(PathOf("Engine"), variable, "stone.obj");

        if (variable == "$(GameDirectory)")
            path = Path.Combine(variable, "stone.obj");

        // Such a copy had the game folder and the engine of a new level. A folder with a name as long takes the place of the old one in the bytes.
        source.Level.Settings.GameDirectory = @"C:\" + new string('g', OldFolder.Length - 3);
        target.Level.Settings.GameDirectory = PathOf("Two");

        byte[] bytes = ClipboardHelper.ToBytes(source.Workspace.Get<LevelClipboard>().Copy(AddModel(source, path)));
        int start = bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(source.Level.Settings.GameDirectory));

        Assert.IsTrue(start > 0);
        Encoding.UTF8.GetBytes(OldFolder).CopyTo(bytes, start);

        ImportedGeometry model = AddModel(target, path).Model;

        target.Workspace.Get<ObjectPlacement>().Place(ClipboardHelper.FromBytes<ObjectClipboardData>(bytes)!, target.Attic, s_sector);

        Assert.AreSame(model, target.Level.Settings.ImportedGeometries.Single());
        Assert.AreSame(model, target.Attic.Objects.OfType<ImportedGeometryInstance>().Single().Model);
        Assert.AreEqual(path, model.Info.Path);
    }

    [TestMethod]
    [DataRow("a piece")]
    [DataRow("the menu")]
    [DataRow("the key")]
    public void AnObjectKeepsItsModel_WhenTheLevelHasTheFileTwice(string way)
    {
        using LevelEditRig rig = CreateRig("One");

        AddModel(rig);

        ImportedGeometryInstance second = AddModel(rig);

        rig.Level.Settings.ImportedGeometryUpdate(second.Model, second.Model.Info with { Scale = 3.0f });
        Paste(rig, second, rig, way);

        Assert.AreEqual(2, rig.Level.Settings.ImportedGeometries.Count);
        Assert.AreSame(second.Model, rig.Attic.Objects.OfType<ImportedGeometryInstance>().Single().Model);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "The other folder has no such files")]
    [DataRow(true, DisplayName = "The other folder has other files of the names")]
    public void AModelAndATexture_StayWithTheirRoom_InALevelOfAnotherFolder(bool hasOthers)
    {
        using LevelEditRig source = CreateRig("One");
        using LevelEditRig target = CreateRig("Two");

        AddModel(source);
        AddTexture(source);

        if (hasOthers)
        {
            AddModel(target);
            AddTexture(target);
        }
        else
        {
            File.Delete(PathOf("Two/stone.obj"));
            File.Delete(PathOf("Two/floor.png"));
        }

        string before = target.Save();

        source.Workspace.Selection.SelectRooms([source.Hall]);
        target.Workspace.Get<LevelClipboard>().AddRooms(source.Workspace.Get<LevelClipboard>().CopyRooms(), new VectorInt2(40, 0));

        Room pasted = target.Level.ExistingRooms.Single(room => room != target.Hall && room != target.Attic);
        var texture = (LevelTexture)pasted.Sectors[2, 3].GetFaceTexture(SectorFace.Floor).Texture;

        AssertFile(target, pasted.Objects.OfType<ImportedGeometryInstance>().Single().Model, "One/stone.obj");
        CollectionAssert.Contains(target.Level.Settings.Textures, texture);
        Assert.AreEqual(PathOf("One/floor.png"), target.Level.Settings.MakeAbsolute(texture.Path));
        Assert.AreEqual(64, texture.Image.Width);
        texture.Reload(target.Level.Settings);
        Assert.IsNull(texture.LoadException);
        Assert.AreEqual(64, texture.Image.Width);
        target.Workspace.Undo.Undo();
        Assert.AreEqual(before, target.Save());
    }

    [TestMethod]
    [DataRow(false, DisplayName = "A piece")]
    [DataRow(true, DisplayName = "By hand")]
    public void AnObjectWhoseModelWasRemoved_ComesWithoutOne(bool byHand)
    {
        using LevelEditRig rig = CreateRig("One");
        ImportedGeometryInstance stone = AddModel(rig);

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new RemoveLevelFile(LevelFileKind.ImportedGeometry, PathOf("One/stone.obj"))).Kind);
        Assert.IsNull(stone.Model);

        if (byHand)
        {
            rig.Workspace.Get<ObjectPlacement>().Place(rig.Workspace.Get<LevelClipboard>().Copy(stone), rig.Attic, s_sector);
        }
        else
        {
            LevelPiece piece = ThroughFile(Pieces(rig).CopyObjectsAsync([rig.IdOf(stone)]).Result);
            LevelEditOutcome outcome = rig.Apply(new AddPiece(piece, rig.IdOf(rig.Attic), s_sector.X, s_sector.Y));

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        }

        Assert.IsNull(rig.Attic.Objects.OfType<ImportedGeometryInstance>().Single().Model);
    }

    [TestMethod]
    public void OuterWalls_AreRefusedInsideOfARoom_AndTakenByItsOwn()
    {
        using var rig = new LevelEditRig();
        LevelPiece wall = Pieces(rig).CopySectorsAsync(rig.IdOf(rig.Hall), new SectorArea(0, 2, 1, 3)).Result;
        LevelPiece wallAndFloor = Pieces(rig).CopySectorsAsync(rig.IdOf(rig.Hall), new SectorArea(0, 2, 2, 3)).Result;
        RoomId attic = rig.IdOf(rig.Attic);
        string before = rig.Save();
        LevelEditOutcome refused = rig.Apply(new AddPiece(wall, attic, 2, 2));

        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible), (refused.Kind, refused.Refusal));
        rig.Workspace.Selection.SelectRooms([rig.Attic]);
        rig.Workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(2, 2, 2, 2) });
        Assert.IsFalse(rig.Workspace.Get<SectorClipboard>().Paste(new SectorsClipboardData(rig.Hall, new RectangleInt2(0, 2, 0, 4))));
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
        rig.Workspace.Selection.SelectRooms([rig.Hall]);
        Assert.AreEqual(before, rig.Save());

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new AddPiece(wall, attic, 0, 2)).Kind);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new AddPiece(wallAndFloor, attic, 2, 2)).Kind);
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

    private string PathOf(string name)
        => Path.GetFullPath(Path.Combine(_folder, name));

    private LevelEditRig CreateRig(string folder)
    {
        var rig = new LevelEditRig(TRVersion.Game.TombEngine);

        rig.Level.Settings.LevelFilePath = PathOf(Path.Combine(folder, "level.prj2"));

        return rig;
    }

    // By an extension, by the menu over a sector, or by Ctrl+V and a click.
    private static void Paste(LevelEditRig source, ObjectInstance copied, LevelEditRig target, string way)
    {
        var placement = target.Workspace.Get<ObjectPlacement>();
        LevelClipboard clipboard = target.Workspace.Get<LevelClipboard>();

        if (way == "a piece")
        {
            LevelPiece piece = ThroughFile(Pieces(source).CopyObjectsAsync([source.IdOf(copied)]).Result);
            LevelEditOutcome outcome = target.Apply(new AddPiece(piece, target.IdOf(target.Attic), s_sector.X, s_sector.Y));

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
            return;
        }

        ObjectClipboardData data = source.Workspace.Get<LevelClipboard>().Copy(copied);

        if (way == "the key")
        {
            placement.Place(new EditorActionPlace(false, (_, _) => clipboard.MakeObject(data)!), target.Attic, s_sector);
            return;
        }

        using IDisposable? step = target.Workspace.Undo.BeginObjectStep();

        placement.Place(data, target.Attic, s_sector);
    }

    private static ImportedGeometryInstance AddModel(LevelEditRig rig)
        => AddModel(rig, Stored("stone.obj"));

    private static ImportedGeometryInstance AddModel(LevelEditRig rig, string path)
    {
        var model = new ImportedGeometry();
        var instance = new ImportedGeometryInstance { Model = model, Position = new Vector3(1536.0f, 0.0f, 1536.0f) };

        rig.Level.Settings.ImportedGeometryUpdate(model, new ImportedGeometryInfo(path, IOSettingsPresets.GeometryImportSettingsPresets[0].Settings));
        rig.Level.Settings.ImportedGeometries.Add(model);
        rig.Hall.AddObject(rig.Level, instance);

        return instance;
    }

    private static void AddTexture(LevelEditRig rig)
    {
        var texture = new LevelTexture(rig.Level.Settings, Stored("floor.png"));

        rig.Level.Settings.Textures.Add(texture);
        rig.Hall.Sectors[2, 3].SetFaceTexture(SectorFace.Floor, new TextureArea { Texture = texture, TexCoord1 = new Vector2(64.0f, 0.0f), TexCoord2 = new Vector2(64.0f, 64.0f), TexCoord3 = new Vector2(0.0f, 64.0f) });
        rig.Hall.BuildGeometry();
    }

    private static string Stored(string name)
        => LevelSettings.VariableCreate(VariableType.LevelDirectory) + Path.DirectorySeparatorChar + name;

    // Not a copy of a model of the level, which counts as equal.
    private static void AssertIsOfLevel(LevelEditRig rig, ImportedGeometry model)
        => Assert.IsTrue(rig.Level.Settings.ImportedGeometries.Exists(known => ReferenceEquals(known, model)), "The level has another copy of the model.");

    // Also after the model was read again, as when the level is opened.
    private void AssertFile(LevelEditRig rig, ImportedGeometry model, string file)
    {
        Assert.AreEqual(PathOf(file), rig.Level.Settings.MakeAbsolute(model.Info.Path));

        BoundingBox before = model.LoadedModel!.BoundingBox;

        rig.Level.Settings.ImportedGeometryUpdate(model, model.Info);
        Assert.IsNull(model.LoadException);
        Assert.AreEqual(before, model.LoadedModel!.BoundingBox);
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
