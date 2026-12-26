using System.IO;
using System.Numerics;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// The two faces that a diagonal step has past the point where its halves cross, one of the floor and one of the ceiling: their numbers in a file, and their textures through saving,
/// turning, mirroring and picking.
/// </summary>
[TestClass]
public class CrossingStepFacesTests
{
    private const int Click = Level.FullClickHeight;
    private const string FileName = "crossing.prj2";

    private static readonly VectorInt2 s_step = new(1, 2);

    [TestMethod]
    public void TheNumbersOfTheFacesAreTheOnesInTheFiles()
    {
        // The numbers are stored in project files. New faces go behind the last one.
        Assert.AreEqual(99, (int)SectorFace.Wall_Diagonal_QA_Reverse);
        Assert.AreEqual(100, (int)SectorFace.Wall_Diagonal_WS_Reverse);
        Assert.AreEqual(101, (int)SectorFace.Count);
    }

    [TestMethod]
    public void TheTexturesOfTheFacesComeBackFromASavedLevel()
    {
        Room room = CreateLevel(crossing: true).Rooms[0]!;

        room.Sectors[s_step.X, s_step.Y].SetFaceTexture(SectorFace.Wall_Diagonal_QA_Reverse, TextureArea.Invisible);
        room.Sectors[s_step.X, s_step.Y].SetFaceTexture(SectorFace.Wall_Diagonal_WS_Reverse, TextureArea.Invisible);

        Level loaded = SaveAndLoad(room.Level);
        Sector sector = loaded.Rooms[0]!.Sectors[s_step.X, s_step.Y];

        CollectionAssert.AreEquivalent(new[] { SectorFace.Wall_Diagonal_QA_Reverse, SectorFace.Wall_Diagonal_WS_Reverse }, sector.GetFaceTextures().Keys);
        Assert.AreEqual(TextureArea.Invisible, sector.GetFaceTexture(SectorFace.Wall_Diagonal_QA_Reverse));
        Assert.IsTrue(sector.Floor.HalvesCross && sector.Ceiling.HalvesCross);
        Assert.IsFalse(loaded.Settings.HasUnknownData);
    }

    [TestMethod]
    public void ATextureLeftFromAStepThatNoLongerCrossesDrawsNothingAndIsNotSaved()
    {
        Room room = CreateLevel(crossing: false).Rooms[0]!;
        Sector sector = room.Sectors[s_step.X, s_step.Y];

        sector.SetFaceTexture(SectorFace.Wall_Diagonal_QA_Reverse, TextureArea.Invisible);
        room.BuildGeometry();

        Assert.IsFalse(room.IsFaceDefined(s_step.X, s_step.Y, SectorFace.Wall_Diagonal_QA_Reverse));
        Assert.AreEqual(0, SaveAndLoad(room.Level).Rooms[0]!.Sectors[s_step.X, s_step.Y].GetFaceTextures().Count);
    }

    [TestMethod]
    public void TheTexturesFollowATurnedAndAMirroredRoom()
    {
        foreach (bool mirror in new[] { false, true })
        {
            for (int quarters = 0; quarters < 4; quarters++)
            {
                Level level = CreateLevel(crossing: true);
                Room room = level.Rooms[0]!;
                TextureArea floor = Texture(0), ceiling = Texture(100), ordinary = Texture(200);
                Sector before = room.Sectors[s_step.X, s_step.Y];
                before.SetFaceTexture(SectorFace.Wall_Diagonal_QA_Reverse, floor);
                before.SetFaceTexture(SectorFace.Wall_Diagonal_WS_Reverse, ceiling);
                before.SetFaceTexture(SectorFace.Wall_Diagonal_QA, ordinary);
                room.BuildGeometry();
                var transformation = new RectTransformation { MirrorX = mirror, QuadrantRotation = quarters };
                List<(Vector3 Corner, Vector2 Texture)> expected = [.. Corners(room).Select(point => (Turned(point.Corner), point.Texture))];

                room = level.TransformRooms([room], transformation)[0];
                room.BuildGeometry();

                string name = $"mirror {mirror}, {quarters} quarters";
                List<(Vector3 Corner, Vector2 Texture)> actual = Corners(room);

                Assert.AreEqual(9, expected.Count, "Three triangles have a texture.");
                Assert.AreEqual(expected.Count, actual.Count, name);

                foreach ((Vector3 corner, Vector2 texture) in expected)
                {
                    Assert.IsTrue(actual.Exists(point => Vector3.Distance(point.Corner, corner) < 0.1f && Vector2.Distance(point.Texture, texture) < 0.01f),
                        $"{name}: no corner at {corner} with {texture} in {string.Join(" ", actual)}");
                }

                Vector3 Turned(Vector3 corner)
                {
                    // The middle of a room of the same size on X and Z stays where it is.
                    float middle = room.NumXSectors * Level.SectorSizeUnit / 2.0f;
                    var fromMiddle = new Vector2(corner.X - middle, corner.Z - middle);

                    if (mirror)
                        fromMiddle.X = -fromMiddle.X;

                    for (int i = 0; i < quarters; i++)
                        fromMiddle = new Vector2(-fromMiddle.Y, fromMiddle.X);

                    return new Vector3(fromMiddle.X + middle, corner.Y, fromMiddle.Y + middle);
                }
            }
        }
    }

    [TestMethod]
    public void ATexturingRuleForWallsTakesTheFaces()
    {
        Room room = CreateLevel(crossing: true).Rooms[0]!;
        var area = new RectangleInt2(s_step, s_step);

        SectorFace[] faces = [.. FaceSelector.Select(room, area, new FaceRule(FaceSurfaces.All)).Select(static face => face.Face)];

        CollectionAssert.IsSubsetOf(new[] { SectorFace.Wall_Diagonal_QA, SectorFace.Wall_Diagonal_QA_Reverse, SectorFace.Wall_Diagonal_WS, SectorFace.Wall_Diagonal_WS_Reverse }, faces);
    }

    // The textured corners in the room.
    private static List<(Vector3 Corner, Vector2 Texture)> Corners(Room room)
    {
        RoomGeometry geometry = room.RoomGeometry;
        var corners = new List<(Vector3 Corner, Vector2 Texture)>();

        for (int i = 0; i < geometry.VertexPositions.Count; i++)
        {
            TextureArea texture = geometry.TriangleTextureAreas[i / 3];

            if (texture.Texture is null)
                continue;

            corners.Add((geometry.VertexPositions[i], (i % 3) switch { 0 => texture.TexCoord0, 1 => texture.TexCoord1, _ => texture.TexCoord2 }));
        }

        return corners;
    }

    private static TextureArea Texture(int x)
        => new() { Texture = TextureInvisible.Instance, TexCoord0 = new Vector2(x, 0), TexCoord1 = new Vector2(x + 50, 0), TexCoord2 = new Vector2(x + 50, 50), TexCoord3 = new Vector2(x, 50) };

    // A room with a diagonal step on the floor and on the ceiling of one sector. The step halves are past the main halves at the end of the higher X when they cross.
    private static Level CreateLevel(bool crossing)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Crossing", 6, 6);
        int past = crossing ? 1 : -1;

        room.FloorCorners(s_step.X, s_step.Y, 3 * Click, 3 * Click, Click, 3 * Click, DiagonalSplit.XnZp)
            .StepHalf(s_step.X, s_step.Y, floor: true, Click, (3 + past) * Click)
            .CeilingCorners(s_step.X, s_step.Y, 9 * Click, 9 * Click, 11 * Click, 9 * Click, DiagonalSplit.XnZp)
            .StepHalf(s_step.X, s_step.Y, floor: false, 11 * Click, (9 - past) * Click);

        return builder.Build();
    }

    private static Level SaveAndLoad(Level level)
    {
        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, level);
        stream.Position = 0;

        return Prj2Loader.LoadFromPrj2(FileName, stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}
