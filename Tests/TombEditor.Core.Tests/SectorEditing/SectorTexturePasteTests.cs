using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// A paste of textures begins at the corner of the selection and stays inside the selection and the room, but it reaches all four border walls, unlike the paste of the sectors themselves.
/// </summary>
[TestClass]
public sealed class SectorTexturePasteTests
{
    private const int Size = 8;

    private static readonly LevelTexture s_picture = new();

    [TestMethod]
    public void AWholeRoomTakesTheTexturesOfAllFourBorderWalls()
    {
        (Room source, Room target) = CreateRooms();
        FaceTexturePlan plan = SectorTexturePaste.Plan(target, VectorInt2.Zero, null, Copy(source, source.LocalArea));

        Assert.AreEqual(0, plan.NotDrawn);

        foreach (SectorFaceIdentity face in new SectorFaceIdentity[]
        {
            new(0, 3, SectorFace.Wall_PositiveX_Middle), new(Size - 1, 3, SectorFace.Wall_NegativeX_Middle), new(3, 0, SectorFace.Wall_PositiveZ_Middle), new(3, Size - 1, SectorFace.Wall_NegativeZ_Middle)
        })
        {
            Assert.IsTrue(plan.Writes.Any(write => write.Face == face), face.Face.ToString());
        }
    }

    [TestMethod]
    public void WhatSticksOutOfTheRoomOrTheSelectionIsNoPartOfThePaste()
    {
        (Room source, Room target) = CreateRooms();
        IReadOnlyList<DrawnFaceTexture>[,] copied = Copy(source, new RectangleInt2(2, 2, 4, 4));
        SectorRegion within = SectorRegion.FromRectangles([new RectangleInt2(1, 1, 1, 1), new RectangleInt2(2, 2, 2, 2)]);

        FaceTexturePlan selected = SectorTexturePaste.Plan(target, new VectorInt2(1, 1), within, copied);
        FaceTexturePlan atTheEdge = SectorTexturePaste.Plan(target, new VectorInt2(Size - 2, Size - 2), null, copied);

        CollectionAssert.AreEquivalent(new[] { new VectorInt2(1, 1), new VectorInt2(2, 2) }, SectorsOf(selected));
        Assert.AreEqual(0, selected.NotDrawn);
        CollectionAssert.AreEquivalent(new[] { new VectorInt2(Size - 2, Size - 2) }, SectorsOf(atTheEdge));
        Assert.AreEqual(6, atTheEdge.NotDrawn, "The floors and the ceilings of three sectors lie on border walls. Those outside the room do not count.");
    }

    private static VectorInt2[] SectorsOf(FaceTexturePlan plan)
        => [.. plan.Writes.Select(static write => write.Face.Position).Distinct()];

    private static IReadOnlyList<DrawnFaceTexture>[,] Copy(Room room, RectangleInt2 area)
    {
        var copied = new IReadOnlyList<DrawnFaceTexture>[area.Width + 1, area.Height + 1];

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                copied[x - area.X0, z - area.Y0] = FaceTextureCopy.Read(room, x, z);
        }

        return copied;
    }

    private static (Room Source, Room Target) CreateRooms()
    {
        var level = new Level();
        Room source = level.Rooms[0] = new Room(level, Size, Size, Vector3.One, "Source");
        Room target = level.Rooms[1] = new Room(level, Size, Size, Vector3.One, "Target");

        level.Settings.DefaultTexture = new TextureArea { Texture = s_picture, TexCoord1 = new Vector2(64, 0), TexCoord2 = new Vector2(64, 64), TexCoord3 = new Vector2(0, 64) };
        source.Rebuild(relight: false);

        return (source, target);
    }
}
