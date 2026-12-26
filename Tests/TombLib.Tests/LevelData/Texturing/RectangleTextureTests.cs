using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Texturing;

/// <summary>
/// The rectangle, the turns and the mirroring that are read back from the texture of a face: put on the face again, they give the same texture, whatever the shape of the face is.
/// </summary>
[TestClass]
public class RectangleTextureTests
{
    private const int Click = Level.FullClickHeight;

    // A room with every shape of face: squares, triangles along both diagonals, diagonal steps, a diagonal wall, walls with sloped edges and walls that are triangles.
    private static Room BuildRoom()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 14, 8);

        for (int z = 2; z <= 4; z += 2)
        {
            bool toggled = z == 4;

            hall.FloorCorners(2, z, Click, Click, 0, 0, splitToggled: toggled);
            hall.FloorCorners(4, z, 3 * Click, 0, 0, 0, splitToggled: toggled);
            hall.FloorCorners(6, z, 0, 2 * Click, Click, 0, splitToggled: toggled);
            hall.CeilingCorners(4, z, 9 * Click, 12 * Click, 12 * Click, 12 * Click, splitToggled: toggled);
            hall.CeilingCorners(6, z, 12 * Click, 10 * Click, 11 * Click, 12 * Click, splitToggled: toggled);
            hall.FloorCorners(8, z, Click, Click, Click, Click, DiagonalSplit.XnZp, toggled);
            hall.FloorCorners(10, z, Click, Click, Click, Click, DiagonalSplit.XpZp, toggled);
            hall.CeilingCorners(8, z, 10 * Click, 10 * Click, 10 * Click, 10 * Click, DiagonalSplit.XpZn, toggled);
            hall.CeilingCorners(10, z, 10 * Click, 10 * Click, 10 * Click, 10 * Click, DiagonalSplit.XnZn, toggled);
        }

        hall.DiagonalWall(12, 3, DiagonalSplit.XnZp);
        builder.Build();

        return hall.Room;
    }

    [TestMethod]
    public void WhatIsReadFromAFaceGivesItTheSameTextureAgain()
    {
        Room room = BuildRoom();
        IReadOnlyList<SectorFaceIdentity> faces = FaceSelector.Select(room, room.LocalArea, new FaceRule(FaceSurfaces.All));
        Rectangle2[] areas = [new(64, 128, 128, 192), new(16, 8, 48, 24), new(3, 200, 131, 211)];
        var failures = new List<string>();
        var shapes = new HashSet<(bool Wall, FaceShape Shape)>();

        foreach (SectorFaceIdentity face in faces)
        {
            shapes.Add((face.Face.IsWall(), room.GetFaceShape(face.Position.X, face.Position.Y, face.Face)));

            foreach (Rectangle2 area in areas)
            foreach (bool uvFixer in new[] { true, false })
            foreach (bool mirror in new[] { false, true })
            for (int turns = 0; turns < 4; turns++)
            {
                TextureArea stored = Fill(room, face, area, turns, mirror, uvFixer);
                RectangleTexture? read = RectangleTexture.Find(room, face.Position, face.Face, stored);
                string name = $"{face.Position} {face.Face}, turns {turns}, mirror {mirror}, fixer {uvFixer}";

                if (read is not { } found)
                    failures.Add(name + ": nothing was read.");
                else if (Fill(room, face, found.Area, found.QuarterTurns, found.Mirror, found.UvFixer) is var again && again != stored)
                    failures.Add($"{name}: {found} gives {again}, not {stored}.");
                else if (uvFixer && found != new RectangleTexture(area, turns, mirror, true))
                    failures.Add($"{name}: read as {found}.");
            }
        }

        // The second triangle of a square floor has no shape of its own, but it takes a texture.
        CollectionAssert.IsSubsetOf(new[] { (false, FaceShape.Quad), (false, FaceShape.Triangle), (false, FaceShape.Unknown), (true, FaceShape.Quad), (true, FaceShape.Triangle) }, shapes.ToArray());
        Assert.AreEqual(0, failures.Count, failures.Count + "\n" + string.Join("\n", failures.Take(20)));
    }

    [TestMethod]
    public void ACutCornerAndAFaceThatChangedItsShapeHaveNoRectangle()
    {
        Room room = BuildRoom();
        var slope = new SectorFaceIdentity(4, 2, SectorFace.Floor);
        TextureArea cut = Fill(room, new SectorFaceIdentity(1, 1, SectorFace.Floor), new Rectangle2(0, 0, 64, 64), 1, true, true);
        TextureArea triangle = Fill(room, slope, new Rectangle2(0, 0, 64, 64), 0, false, true);

        cut.TexCoord1.X += 5;
        Assert.IsNull(RectangleTexture.Find(room, new VectorInt2(1, 1), SectorFace.Floor, cut));

        // The floor is flat again, but keeps the three corners of its triangle.
        room.Sectors[4, 2].Floor.SetHeight(0);
        room.BuildGeometry();

        Assert.IsNull(RectangleTexture.Find(room, slope.Position, slope.Face, triangle));
    }

    private static TextureArea Fill(Room room, SectorFaceIdentity face, Rectangle2 area, int turns, bool mirror, bool uvFixer)
    {
        TextureArea texture = TextureAreas.FromRectangle(TextureInvisible.Instance, area, turns, mirror, BlendMode.Normal, false);

        if (face.Face.IsCeiling())
            texture.Mirror();

        Assert.IsTrue(FaceTextureFit.TryFit(room, face.Position, face.Face, texture, uvFixer, true, out TextureArea fitted));

        return fitted;
    }
}
