using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Commands.CopyPaste;

/// <summary>
/// A paste of textures only: one undo step that changes the textures of the selected room and nothing else, also in its flip room and in another level, and a message about what was left out.
/// Also what a paste of whole sectors does with textures that the level does not have.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TexturePasteTests
{
    private const string PicturePath = "textures/walls.png";
    private const int Step = Level.FullClickHeight;

    [TestMethod]
    public void TheFacesOfTheCopyComeBackFromTheirBytes()
    {
        using var scenario = new Scenario();
        RectangleInt2 area = scenario.Source.LocalArea;
        IReadOnlyList<DrawnFaceTexture>[,] faces = scenario.Copy(area).GetDrawnFaces(scenario.Level.Settings.Textures);

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                CollectionAssert.AreEqual(FaceTextureCopy.Read(scenario.Source, x, z).ToArray(), faces[x, z].ToArray(), $"Sector {x}, {z}");
        }
    }

    // The Remap texture window leaves the area of a texture that it takes away, and a texture need not come from a file.
    [TestMethod]
    public void ACopyTellsAFaceWithoutATextureFromOneWithATextureThatHasNoFile()
    {
        using var scenario = new Scenario();
        Sector source = scenario.Source.Sectors[1, 1];
        TextureArea area = source.GetFaceTexture(SectorFace.Floor);

        source.SetFaceTexture(SectorFace.Floor, area with { Texture = null });
        source.SetFaceTexture(SectorFace.Ceiling, area with { Texture = new PathTexture(scenario.Level.Settings, "") });

        SectorsClipboardData copy = scenario.Copy(new RectangleInt2(1, 1, 1, 1));
        Sector copied = copy.GetSectors(scenario.Level.Settings.Textures)[0, 0];
        IReadOnlyList<DrawnFaceTexture> drawn = copy.GetDrawnFaces(scenario.Level.Settings.Textures)[0, 0];

        Assert.IsNull(copied.GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreNotEqual(TextureArea.None, copied.GetFaceTexture(SectorFace.Floor));
        Assert.AreSame(UnknownTexture.Instance, copied.GetFaceTexture(SectorFace.Ceiling).Texture);
        Assert.IsFalse(drawn.Any(static face => face.Face == SectorFace.Floor));
        Assert.AreSame(UnknownTexture.Instance, drawn.Single(static face => face.Face == SectorFace.Ceiling).Texture.Texture);
    }

    [TestMethod]
    public void TheFlipRoomTakesTheTexturesOfTheWholeRoomInOneStep_AndUndoAndRedoAreExact()
    {
        using var scenario = new Scenario();
        Room flipped = scenario.Flipped;
        Sector[] before = Snapshot(flipped);
        Sector[] source = Snapshot(scenario.Source);
        TextureArea[] shownBefore = flipped.Drawn.TriangleTextures();
        List<object> heard = [];
        flipped.RebuildLighting(highQualityLighting: false);
        Vector3[] light = [.. flipped.Drawn.Colors];

        using IDisposable listening = scenario.Workspace.Hear(heard.Add);
        scenario.Paste(scenario.Copy(scenario.Source.LocalArea), flipped, new VectorInt2(0, 0));

        Assert.IsTrue(before.Zip(Snapshot(flipped)).All(static pair => pair.First.HasSameShape(pair.Second)));
        CollectionAssert.AreEqual(scenario.Source.Drawn.TriangleTextures(), flipped.Drawn.TriangleTextures());
        AssertSame(source, scenario.Source, "The room that was copied stays.");
        Assert.IsFalse(flipped.PendingRelight);
        CollectionAssert.AreEqual(light, flipped.Drawn.Colors.ToArray(), "Textures do not change the light.");
        Assert.AreEqual(1, heard.OfType<RoomTextureChangedMessage>().Count());
        Assert.AreEqual(0, heard.OfType<RoomGeometryChangedMessage>().Count());
        Assert.AreEqual(0, heard.OfType<NotificationPostedMessage>().Count(), "Nothing was left out.");

        Sector[] pasted = Snapshot(flipped);
        TextureArea[] shown = flipped.Drawn.TriangleTextures();

        scenario.Workspace.Undo.Undo();
        AssertSame(before, flipped, "undo");
        CollectionAssert.AreEqual(shownBefore, flipped.Drawn.TriangleTextures());
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible, "The paste is one step.");

        scenario.Workspace.Undo.Redo();
        AssertSame(pasted, flipped, "redo");
        CollectionAssert.AreEqual(shown, flipped.Drawn.TriangleTextures());
    }

    [TestMethod]
    public void TheFacesThatTheRoomDoesNotDrawAreInOneMessage()
    {
        using var scenario = new Scenario();
        List<NotificationPostedMessage> messages = [];

        // The step of the source has four walls that the flat room does not have.
        using IDisposable listening = scenario.Workspace.Hear(message => messages.AddRange(message is NotificationPostedMessage posted ? [posted] : []));
        scenario.Paste(scenario.Copy(new RectangleInt2(3, 3, 3, 3)), scenario.Flat, new VectorInt2(5, 5));

        Assert.AreEqual("Textured faces left out because the room does not draw them: 4.", messages.Single().Text);
        Assert.AreEqual(0, scenario.Flat.Sectors[5, 5].Floor.Max);
        Assert.AreEqual(scenario.Source.Sectors[3, 3].GetFaceTexture(SectorFace.Floor), scenario.Flat.Sectors[5, 5].GetFaceTexture(SectorFace.Floor));
    }

    [TestMethod]
    public void OneSelectedSectorTakesTheWholeCopy_AndSeveralTakeOnlyTheirs()
    {
        using var scenario = new Scenario();
        SectorsClipboardData copy = scenario.Copy(new RectangleInt2(1, 1, 2, 2));

        scenario.Paste(copy, scenario.Flat, new RectangleInt2(4, 4, 4, 5));
        Assert.AreEqual((true, true, false, false), (HasTexture(4, 4), HasTexture(4, 5), HasTexture(5, 4), HasTexture(5, 5)));

        scenario.Paste(copy, scenario.Flat, new VectorInt2(4, 4));
        Assert.AreEqual((true, true, true, true), (HasTexture(4, 4), HasTexture(4, 5), HasTexture(5, 4), HasTexture(5, 5)));

        bool HasTexture(int x, int z)
            => scenario.Flat.Sectors[x, z].GetFaceTexture(SectorFace.Floor) != TextureArea.None;
    }

    [TestMethod]
    public void APasteThatChangesNothingMakesNoStepAndTellsSo()
    {
        using var scenario = new Scenario();
        List<object> heard = [];

        using IDisposable listening = scenario.Workspace.Hear(heard.Add);
        scenario.Paste(scenario.Copy(new RectangleInt2(1, 1, 2, 2)), scenario.Source, new VectorInt2(1, 1));

        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
        Assert.IsFalse(scenario.Workspace.Document.HasUnsavedChanges);
        Assert.AreEqual(1, heard.OfType<NotificationPostedMessage>().Count());
        Assert.AreEqual(0, heard.OfType<RoomTextureChangedMessage>().Count());
    }

    // The copy names each texture by its file, as another window of the program needs it too.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AnotherLevelTakesTheTexturesThatItHas(bool hasTexture)
    {
        using var scenario = new Scenario();
        SectorsClipboardData copy = scenario.Copy(new RectangleInt2(1, 1, 1, 1));
        TextureArea copied = scenario.Source.Sectors[1, 1].GetFaceTexture(SectorFace.Floor);

        Level other = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var own = new PathTexture(other.Settings, "textures/other.png");
        other.Settings.Textures.Add(own);

        if (hasTexture)
            other.Settings.Textures.Add(new PathTexture(other.Settings, PicturePath));

        Room room = other.Rooms[0];
        TextureArea before = copied with { Texture = own };
        room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, before);
        room.Rebuild(relight: false);
        scenario.Workspace.Open(other);

        List<NotificationPostedMessage> messages = [];
        using IDisposable listening = scenario.Workspace.Hear(message => messages.AddRange(message is NotificationPostedMessage posted ? [posted] : []));
        scenario.Paste(copy, room, new VectorInt2(2, 2));

        TextureArea after = room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor);
        Assert.AreEqual(hasTexture ? copied with { Texture = other.Settings.Textures[1] } : before, after);
        Assert.AreEqual(hasTexture, scenario.Workspace.Undo.UndoPossible);
        Assert.AreEqual(hasTexture ? "" : "Textured faces left out because the level does not have their textures: 2.", string.Join("|", messages.Select(static message => message.Text)));
    }

    // The paste of the whole sectors: a face whose new texture the level lacks, or whose picture was not loaded where it was copied, keeps its own. An undo brings back exactly what was there.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void APasteOfSectorsKeepsTheTexturesOfFacesWhoseNewOneIsUnknown(bool isLoaded)
    {
        using var scenario = new Scenario();
        Sector source = scenario.Source.Sectors[3, 3];

        if (!isLoaded)
            source.SetFaceTexture(SectorFace.Floor, source.GetFaceTexture(SectorFace.Floor) with { Texture = new LevelTexture() });

        source.SetFaceTexture(SectorFace.Ceiling, TextureArea.Invisible);
        SectorsClipboardData copy = scenario.Copy(new RectangleInt2(3, 3, 3, 3));

        Level other = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var own = new PathTexture(other.Settings, "textures/other.png");
        other.Settings.Textures.Add(own);

        Room room = other.Rooms[0];
        TextureArea floor = source.GetFaceTexture(SectorFace.Floor) with { Texture = own };
        room.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, floor);
        room.Sectors[2, 2].SetFaceTexture(SectorFace.Ceiling, floor);
        room.Rebuild(relight: false);
        scenario.Workspace.Open(other);
        Sector[] before = Snapshot(room);

        scenario.Workspace.Selection.SelectRooms([room]);
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(2, 2, 2, 2) });
        scenario.Workspace.Get<SectorClipboard>().Paste(copy);

        Assert.AreEqual(source.Floor.Max, room.Sectors[2, 2].Floor.Max);
        Assert.AreEqual(floor, room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor));
        Assert.AreEqual(TextureArea.Invisible, room.Sectors[2, 2].GetFaceTexture(SectorFace.Ceiling));
        Assert.AreEqual(TextureArea.None, room.Sectors[2, 2].GetFaceTexture(SectorFace.Wall_PositiveX_QA));

        scenario.Workspace.Undo.Undo();
        AssertSame(before, room, "undo");
    }

    private static Sector[] Snapshot(Room room)
        => [.. room.Sectors.Cast<Sector>().Select(static sector => sector.Clone())];

    private static void AssertSame(Sector[] expected, Room room, string message)
        => Assert.IsTrue(expected.Zip(room.Sectors.Cast<Sector>()).All(static pair => pair.First.HasSameGeometry(pair.Second)), message);

    // A textured room with a step, its flip room of the same shape without textures, and a flat room without textures.
    private sealed class Scenario : IDisposable
    {
        private readonly ServiceProvider _services;

        public Scenario()
        {
            var builder = new LevelBuilder(TRVersion.Game.TombEngine);
            Level = builder.Level;

            RoomBuilder source = builder.AddRoom("Source", 8, 8).Floor(new RectangleInt2(3, 3, 3, 3), 2 * Step).FloorCorners(5, 2, Step, 0, 0, 0);
            Flat = builder.AddRoom("Flat", 8, 8, new VectorInt3(20, 0, 0)).Room;
            Source = source.Room;
            Flipped = builder.AddFlipRoom(Source, group: 0).Room;
            builder.Build();

            var picture = new PathTexture(Level.Settings, PicturePath);
            Level.Settings.Textures.Add(picture);
            Level.Settings.DefaultTexture = new TextureArea
            {
                Texture = picture, TexCoord0 = new Vector2(0, 64), TexCoord2 = new Vector2(64, 0), TexCoord3 = new Vector2(64, 64),
                BlendMode = BlendMode.Additive, DoubleSided = true, ParentArea = new Rectangle2(0, 0, 128, 128)
            };

            // The rebuild gives every face the default texture, which the level does not keep, so that the other rooms stay without one.
            Source.Rebuild(relight: false);
            Level.Settings.DefaultTexture = TextureArea.None;

            _services = new ServiceCollection().AddSingleton(TestSettings.Create())
                .AddSingleton<ILocalizationService>(new LocalizationService(AppLocalization.CreateEnglish())).AddLocatedDialogServices().AddTombEditorState().BuildServiceProvider();
            Workspace = new Workspace(_services, Level);
        }

        public Workspace Workspace { get; }

        public Level Level { get; }

        public Room Source { get; }

        public Room Flipped { get; }

        public Room Flat { get; }

        // The copy goes through its bytes, as on the clipboard.
        public SectorsClipboardData Copy(RectangleInt2 area)
            => ClipboardHelper.FromBytes<SectorsClipboardData>(ClipboardHelper.ToBytes(new SectorsClipboardData(Source, area)))
                ?? throw new AssertFailedException("The bytes hold no sectors.");

        public void Paste(SectorsClipboardData data, Room room, VectorInt2 target)
            => Paste(data, room, new RectangleInt2(target, target));

        public void Paste(SectorsClipboardData data, Room room, RectangleInt2 target)
        {
            Workspace.Selection.SelectRooms([room]);
            Workspace.Selection.SelectSectors(new SectorSelection { Region = target });
            Workspace.Get<SectorClipboard>().PasteTextures(data);
        }

        public void Dispose()
        {
            Workspace.Dispose();
            _services.Dispose();
        }
    }

    // A texture whose picture has the name of its file, by which the copy finds it again, without there being a file.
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
