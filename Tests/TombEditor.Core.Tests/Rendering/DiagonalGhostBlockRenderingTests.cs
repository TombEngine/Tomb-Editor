using System.Numerics;
using TombEditor.Rendering;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// Ghost blocks with a diagonal of their own: a body over each half that the ghost block moves, a body from the floor to the ceiling for a half that is a wall, and three handles for each half. With a
/// folder in the variable TOMBEDITOR_RENDER_DIR the pictures of them, and of a drawn step whose halves cross, are written there.
/// </summary>
[TestClass]
public sealed class DiagonalGhostBlockRenderingTests
{
    private const int ProbeSize = 65;
    private const int PictureSize = 640;
    private const int Click = Level.FullClickHeight;

    private static readonly VectorInt2 s_place = new(4, 4);

    [TestMethod]
    [DataRow(DiagonalSplit.XnZp)]
    [DataRow(DiagonalSplit.XpZp)]
    [DataRow(DiagonalSplit.XpZn)]
    [DataRow(DiagonalSplit.XnZn)]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void EachHalfHasABodyAtItsOwnHeight_AndAWallReachesTheCeiling(DiagonalSplit split)
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        var ghost = new GhostBlockInstance { SectorPosition = s_place };
        room.AddObject(level, ghost);
        room.BuildGeometry();

        Vector3 middle = room.WorldPos + new Vector3((s_place.X + 0.5f) * Level.SectorSizeUnit, 0.0f, (s_place.Y + 0.5f) * Level.SectorSizeUnit);
        Vector3 toMain = SideOf(split.GetMainCorner()) * 200.0f;

        // The end of the wall is a little below the drawn ceiling, which must not be in range.
        float ceiling = room.Sectors[s_place.X, s_place.Y].Ceiling.Min - 130.0f;

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ProbeSize, ProbeSize);

        ghost.SetShape(Halves(split, 4, 2), default, wallHalf: false);

        Assert.IsTrue(IsDrawn(toMain, 4 * Click), "The main half is four clicks up.");
        Assert.IsFalse(IsDrawn(-toMain, 4 * Click));
        Assert.IsTrue(IsDrawn(-toMain, 2 * Click), "The step half is two clicks up.");
        Assert.IsFalse(IsDrawn(toMain, 2 * Click));

        ghost.SetShape(Halves(split, 0, 2), Halves(split, 0, 0), wallHalf: true);

        Assert.IsTrue(IsDrawn(toMain, ceiling), "The wall ends at the ceiling.");
        Assert.IsFalse(IsDrawn(-toMain, ceiling));
        Assert.IsTrue(IsDrawn(-toMain, 2 * Click), "The open half is two clicks up.");

        AssertNoValidationErrors(device);

        // From above, with nothing but what is half a click around the height in range, so the sides of the bodies, which are seen edge on, count for nothing.
        bool IsDrawn(Vector3 offset, float height)
        {
            Vector3 point = middle + offset + new Vector3(0.0f, height, 0.0f);
            Matrix4x4 projection = Matrix4x4.CreateTranslation(-point) * Matrix4x4.CreateRotationX(MathF.PI / 2.0f)
                * Matrix4x4.CreateScale(1.0f / 64.0f, 1.0f / 64.0f, 1.0f / 256.0f) * Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
            var camera = new ArcBallCamera(point, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
            RenderScene scene = CreateScene(level, camera, projection, ProbeSize, ghost: null, cameraPreview: true);
            byte[] pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));

            return pixels[(((ProbeSize / 2 * ProbeSize) + (ProbeSize / 2)) * 4) + 3] != 0;
        }
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void TheHandlesOfBothHalvesAreDrawn_AndTheSelectedOneIsHollow()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        var ghost = new GhostBlockInstance { SectorPosition = s_place, Floor = Halves(DiagonalSplit.XnZp, 4, 1) };
        room.AddObject(level, ghost);
        room.BuildGeometry();

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ProbeSize, ProbeSize);

        (SectorEdge Corner, SurfaceHalf Half)[] handles = [.. ghost.GetHandles(floor: true)];
        Assert.AreEqual(6, handles.Length);

        foreach ((SectorEdge corner, SurfaceHalf half) in handles)
        {
            ghost.SelectedCorner = null;
            Assert.IsTrue(IsFilled(corner, half), $"{corner} {half}");

            ghost.SelectHandle(floor: true, corner, half);
            Assert.IsFalse(IsFilled(corner, half), $"{corner} {half}, selected");
        }

        AssertNoValidationErrors(device);

        // From above, with only the top of the handle in range and none of the body, which ends lower.
        bool IsFilled(SectorEdge corner, SurfaceHalf half)
        {
            Vector3 point = ghost.GetHandlePosition(floor: true, corner, half) + new Vector3(0.0f, 100.0f, 0.0f);
            Matrix4x4 projection = Matrix4x4.CreateTranslation(-point) * Matrix4x4.CreateRotationX(MathF.PI / 2.0f)
                * Matrix4x4.CreateScale(1.0f / 64.0f, 1.0f / 64.0f, 1.0f / 128.0f) * Matrix4x4.CreateTranslation(0.0f, 0.0f, 0.5f);
            var camera = new ArcBallCamera(point, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
            RenderScene scene = CreateScene(level, camera, projection, ProbeSize, ghost, cameraPreview: true);
            byte[] pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));

            return pixels[(((ProbeSize / 2 * ProbeSize) + (ProbeSize / 2)) * 4) + 3] != 0;
        }
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void ACrossingStepIsClosedOnBothSides()
    {
        // The step half rises from two clicks below the main half at one end of the diagonal to two clicks above it at the other.
        var step = new SectorSurface { XnZp = 4 * Click, XpZp = 4 * Click, XpZn = 4 * Click, XnZn = 4 * Click, DiagonalSplit = DiagonalSplit.XnZp };
        step.SetStepDiagonal(2 * Click, 6 * Click);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, PictureSize, PictureSize, antialias: false);

        byte[] fromMain = Draw("crossing-step-from-the-main-half", rotationY: -MathF.PI / 4.0f);
        byte[] fromStep = Draw("crossing-step-from-the-step-half", rotationY: 3.0f * MathF.PI / 4.0f);

        // Each side shows one of the two triangles: the usual diagonal face is red, the reverse one green.
        Assert.IsTrue(CountPixels(fromMain, red: false) > 500 != CountPixels(fromMain, red: true) > 500, "One face is seen from the side of the main half.");
        Assert.IsTrue(CountPixels(fromStep, red: false) > 500 != CountPixels(fromStep, red: true) > 500, "The other is seen from the side of the step half.");
        Assert.AreNotEqual(CountPixels(fromMain, red: true) > 500, CountPixels(fromStep, red: true) > 500);
        AssertNoValidationErrors(device);

        byte[] Draw(string name, float rotationY)
        {
            Level level = Level.CreateSimpleLevel();
            Room room = level.Rooms[0];
            Sector sector = room.Sectors[s_place.X, s_place.Y];
            sector.Floor = step;
            SetTextures(room);
            sector.SetFaceTexture(SectorFace.Wall_Diagonal_QA, Plain(220, 30, 30));
            sector.SetFaceTexture(SectorFace.Wall_Diagonal_QA_Reverse, Plain(30, 200, 30));
            room.BuildGeometry();

            return DrawPicture(device, renderer, surface, level, name, rotationY, 4 * Click, ghost: null);
        }
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void AStepAndAWallHalfAreDrawnInPerspective()
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, PictureSize, PictureSize, antialias: false);

        SectorSurface tilted = Halves(DiagonalSplit.XnZp, 4, 1);
        tilted.SetStepDiagonal(2 * Click, 3 * Click);

        byte[] empty = Draw("no-ghost-block", null, default, wall: false, selected: false);
        byte[] step = Draw("ghost-block-step", Halves(DiagonalSplit.XnZp, 4, 1), default, wall: false, selected: false);
        byte[] stepWithHandles = Draw("ghost-block-step-selected", tilted, default, wall: false, selected: true);
        byte[] wall = Draw("ghost-block-wall-half", Halves(DiagonalSplit.XnZp, 0, 1), Halves(DiagonalSplit.XnZp, 0, 0), wall: true, selected: false);
        byte[] wallWithHandles = Draw("ghost-block-wall-half-selected", Halves(DiagonalSplit.XnZp, 0, 1), Halves(DiagonalSplit.XnZp, 0, 0), wall: true, selected: true);

        byte[][] pictures = [empty, step, stepWithHandles, wall, wallWithHandles];

        for (int i = 0; i < pictures.Length; i++)
        {
            for (int j = i + 1; j < pictures.Length; j++)
                Assert.IsFalse(pictures[i].AsSpan().SequenceEqual(pictures[j]), $"The pictures {i} and {j} differ.");
        }

        AssertNoValidationErrors(device);

        byte[] Draw(string name, SectorSurface? floor, SectorSurface ceiling, bool wall, bool selected)
        {
            Level level = Level.CreateSimpleLevel();
            Room room = level.Rooms[0];
            SetTextures(room);
            GhostBlockInstance? ghost = null;

            if (floor is { } offsets)
            {
                ghost = new GhostBlockInstance { SectorPosition = s_place };
                ghost.SetShape(offsets, ceiling, wall);
                room.AddObject(level, ghost);

                if (selected)
                    ghost.SelectHandle(floor: true, SectorEdge.XpZn, SurfaceHalf.Step);
            }

            room.BuildGeometry();
            return DrawPicture(device, renderer, surface, level, name, 3.0f * MathF.PI / 4.0f + 0.5f, 5 * Click, selected ? ghost : null);
        }
    }

    private static byte[] DrawPicture(IRhiDevice device, LevelRenderer renderer, OffscreenSurface surface, Level level, string name, float rotationY, int height, GhostBlockInstance? ghost)
    {
        Room room = level.Rooms[0];
        Vector3 target = room.WorldPos + new Vector3((s_place.X + 0.5f) * Level.SectorSizeUnit, height, (s_place.Y + 0.5f) * Level.SectorSizeUnit);
        var camera = new ArcBallCamera(target, 0.45f, rotationY, -1.57f, 1.57f, 4.5f * Level.SectorSizeUnit, 10, 100000, 0.9f);
        RenderScene scene = CreateScene(level, camera, camera.GetViewProjectionMatrix(PictureSize, PictureSize), PictureSize, ghost, cameraPreview: false);
        byte[] pixels = surface.Draw(new Vector4(0.2f, 0.2f, 0.25f, 1.0f), commands => renderer.RenderFrame(commands, scene, [room]));

        if (Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            ImageC.FromByteArray(pixels, PictureSize, PictureSize).SaveToFile(Path.Combine(folder, name + ".png"));
        }

        return pixels;
    }

    private static RenderScene CreateScene(Level level, ArcBallCamera camera, Matrix4x4 projection, int size, GhostBlockInstance? ghost, bool cameraPreview)
        => new(level, camera, new System.Drawing.Size(size, size), projection, level.Rooms[0], SectorRegion.Empty, SectorSelection.None.Bounds, ArrowType.EntireFace,
            new SectorColoringInfo(ColorScheme.Default), false, false, false, false, false, false, false, false, false, false, false, EditorMode.FaceEdit, 1.5f / 1024.0f,
            highlighted: ghost is null ? null : HighlightedObjects.Create(ghost), showGhostBlocks: true, ghostBlockColor: new Vector4(0.6f, 0.9f, 1.0f, 1.0f), ghostBlockUnfold: 1.0f,
            cameraPreview: cameraPreview);

    private static void SetTextures(Room room)
    {
        TextureArea light = Plain(150, 150, 150);
        TextureArea dark = Plain(115, 115, 115);

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                room.Sectors[x, z].SetFaceTexture(SectorFace.Floor, (x + z) % 2 == 0 ? light : dark);
                room.Sectors[x, z].SetFaceTexture(SectorFace.Floor_Triangle2, (x + z) % 2 == 0 ? light : dark);
            }
        }
    }

    private static TextureArea Plain(byte red, byte green, byte blue)
    {
        var image = ImageC.CreateNew(1, 1);
        image.SetPixel(0, 0, red, green, blue);

        return new TextureArea { Texture = new WadTexture(image), TexCoord0 = Vector2.Zero, TexCoord1 = Vector2.UnitX, TexCoord2 = Vector2.One, TexCoord3 = Vector2.UnitY };
    }

    // Counts the pixels of the red or the green texture, whichever of the first and the third channel holds red.
    private static int CountPixels(byte[] pixels, bool red)
    {
        int count = 0;

        for (int offset = 0; offset < pixels.Length; offset += 4)
        {
            (int low, int green, int high) = (Math.Min(pixels[offset], pixels[offset + 2]), pixels[offset + 1], Math.Max(pixels[offset], pixels[offset + 2]));
            count += red ? (high > 180 && green < 60 && low < 60 ? 1 : 0) : (green > 180 && low > 15 && high < 60 ? 1 : 0);
        }

        return count;
    }

    private static Vector3 SideOf(SectorEdge corner)
        => new(corner is SectorEdge.XpZp or SectorEdge.XpZn ? 1.0f : -1.0f, 0.0f, corner is SectorEdge.XnZp or SectorEdge.XpZp ? 1.0f : -1.0f);

    private static SectorSurface Halves(DiagonalSplit split, int main, int step)
    {
        var surface = new SectorSurface { DiagonalSplit = split };
        surface.SetHeight(main * Click);
        surface.SetHeight(split.GetApex(), step * Click);

        return surface;
    }
}
