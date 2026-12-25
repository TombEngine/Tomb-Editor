using System.Numerics;
using TestSupport;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombEditor.Tests.Surfaces;
using TombEditor.Texturing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests.Texturing;

/// <summary>The clicks of the texturing mouse in the 3D view that work on the texture of a single face: Shift turns it, Ctrl mirrors it and Alt picks it.</summary>
[TestClass]
[DoNotParallelize]
public sealed class FaceTextureClicksTests
{
    private static readonly VectorInt2 s_sector = new(3, 3);
    private static readonly Vector2 s_a = new(0.0f, 64.0f), s_b = new(0.0f, 0.0f), s_c = new(32.0f, 0.0f), s_d = new(32.0f, 64.0f);

    [TestMethod]
    [DataRow(false, DisplayName = "Quad")]
    [DataRow(true, DisplayName = "Triangle")]
    public void AFaceTurnsAndMirrors_AsOneUndoStepEach(bool isTriangle)
    {
        using var scenario = new RoomStructureScenario();
        (Editor editor, Room room) = (scenario.Editor, scenario.Room1);
        Sector sector = room.Sectors[s_sector.X, s_sector.Y];
        TextureArea texture = Quad(new InMemoryTexture(scenario.Level.Settings));

        // An undo only gives a texture back that the level still has.
        scenario.Level.Settings.Textures.Add((LevelTexture)texture.Texture);

        if (isTriangle)
        {
            sector.Floor.XnZn = 256;
            texture.TexCoord3 = texture.TexCoord2;
        }

        texture.DoubleSided = true;
        texture.BlendMode = BlendMode.Additive;
        sector.SetFaceTexture(SectorFace.Floor, texture);
        room.Rebuild(false);
        Assert.AreEqual(isTriangle ? FaceShape.Triangle : FaceShape.Quad, room.GetFaceShape(s_sector.X, s_sector.Y, SectorFace.Floor));

        CollectionAssert.AreEqual(new[] { "UndoStackChanged", "HasUnsavedChangesChanged", "RoomTextureChanged Room 1" },
            RaisedEvents.Of(editor, () => editor.Service<FaceTextureClicks>().Rotate(room, s_sector, SectorFace.Floor)));

        TextureArea turned = OnFace();

        Assert.AreEqual(isTriangle ? (s_c, s_a, s_b, s_b) : (s_d, s_a, s_b, s_c), Corners(turned));
        Assert.AreEqual((BlendMode.Additive, true), (turned.BlendMode, turned.DoubleSided));
        AssertTheGeometryIsCurrent(room);

        editor.UndoManager.Undo();
        Assert.AreEqual(texture, OnFace());
        Assert.IsFalse(editor.UndoManager.UndoPossible, "More than one step.");

        editor.Service<FaceTextureClicks>().Mirror(room, s_sector, SectorFace.Floor);

        TextureArea mirrored = OnFace();

        Assert.AreEqual(isTriangle ? (s_c, s_b, s_a, s_a) : (s_d, s_c, s_b, s_a), Corners(mirrored));
        Assert.AreEqual((BlendMode.Additive, true), (mirrored.BlendMode, mirrored.DoubleSided));
        AssertTheGeometryIsCurrent(room);

        editor.UndoManager.Undo();
        Assert.AreEqual(texture, OnFace());
        Assert.IsFalse(editor.UndoManager.UndoPossible, "More than one step.");

        TextureArea OnFace()
            => sector.GetFaceTexture(SectorFace.Floor);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void APickedTexture_KeepsTheAttributesOfTheSelectedOne_WhenTheOptionIsOn(bool keepsAttributes)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            Editor editor = rig.Editor;
            Sector sector = editor.SelectedRoom.Sectors[s_sector.X, s_sector.Y];
            TextureArea texture = Quad(new InMemoryTexture(editor.Level.Settings));

            editor.Settings.SetAsync(TextureMapSettings.PickTextureWithoutAttributes, keepsAttributes).Wait();
            texture.BlendMode = BlendMode.Subtract;

            TextureArea Pick(SectorFace face, TextureArea onFace)
            {
                editor.SelectedTexture = new TextureArea { Texture = texture.Texture, TexCoord1 = Vector2.One, BlendMode = BlendMode.Screen, DoubleSided = true };
                sector.SetFaceTexture(face, onFace);
                editor.Service<FaceTextureClicks>().Pick(editor.SelectedRoom, s_sector, face);

                return editor.SelectedTexture;
            }

            (BlendMode, bool) attributes = keepsAttributes ? (BlendMode.Screen, true) : (BlendMode.Subtract, false);

            TextureArea floor = Pick(SectorFace.Floor, texture);

            Assert.AreEqual((s_a, s_b, s_c, s_d), Corners(floor));
            Assert.AreEqual(attributes, (floor.BlendMode, floor.DoubleSided));

            // A ceiling is seen from below, so its texture is mirrored on the map.
            TextureArea ceiling = Pick(SectorFace.Ceiling, texture);

            Assert.AreEqual((s_d, s_c, s_b, s_a), Corners(ceiling));
            Assert.AreEqual(attributes, (ceiling.BlendMode, ceiling.DoubleSided));
            Assert.AreEqual((s_d, s_c, s_b, s_a), Corners(Pick(SectorFace.Ceiling_Triangle2, texture)));

            TextureArea triangle = texture;

            triangle.TexCoord3 = triangle.TexCoord2;
            Assert.IsFalse(Pick(SectorFace.Floor, triangle).TextureIsTriangle, "The map selects the whole tile of a triangle.");
            Assert.AreEqual(texture.GetRect().Start, Pick(SectorFace.Ceiling, triangle).GetRect().Start);

            TextureArea invisible = TextureArea.Invisible;

            invisible.BlendMode = BlendMode.Subtract;
            invisible = Pick(SectorFace.Floor, invisible);
            Assert.IsTrue(invisible.TextureIsInvisible);
            Assert.AreEqual(keepsAttributes ? (BlendMode.Screen, true) : (BlendMode.Normal, false), (invisible.BlendMode, invisible.DoubleSided), "The attributes of an invisible face do not count.");

            Assert.AreEqual(Vector2.One, Pick(SectorFace.Floor, TextureArea.None).TexCoord1, "A face without a texture changes nothing.");
        });

    // The clicks change the drawn faces in place, which must give what a rebuild of the room gives.
    private static void AssertTheGeometryIsCurrent(Room room)
    {
        (TextureArea[] textures, int doubleSided) = ([.. room.RoomGeometry.TriangleTextureAreas], room.RoomGeometry.DoubleSidedTriangleCount);

        room.Rebuild(false);
        CollectionAssert.AreEqual(room.RoomGeometry.TriangleTextureAreas, textures);
        Assert.AreEqual(room.RoomGeometry.DoubleSidedTriangleCount, doubleSided);
    }

    private static TextureArea Quad(Texture texture)
        => new() { Texture = texture, TexCoord0 = s_a, TexCoord1 = s_b, TexCoord2 = s_c, TexCoord3 = s_d };

    private static (Vector2, Vector2, Vector2, Vector2) Corners(TextureArea texture)
        => (texture.TexCoord0, texture.TexCoord1, texture.TexCoord2, texture.TexCoord3);

    private sealed class InMemoryTexture : LevelTexture
    {
        public InMemoryTexture(LevelSettings settings)
            : base(settings, "faces.png")
        {
            Image = ImageC.CreateNew(256, 256);
            LoadException = null;
        }
    }
}
