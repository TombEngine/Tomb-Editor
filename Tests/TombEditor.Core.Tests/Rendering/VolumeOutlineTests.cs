using System.Numerics;
using System.Runtime.InteropServices;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>The outline of a volume: where the pointer takes it, how it lights up, and the small icon of a selected volume.</summary>
[TestClass]
public sealed class VolumeOutlineTests
{
    private const int Width = 640;
    private const int Height = 480;

    private static readonly Vector2 s_viewport = new(Width, Height);

    [TestMethod]
    [DataRow(3000.0f, 0.0f)]
    [DataRow(20000.0f, 33.0f)]
    [DataRow(200000.0f, 33.0f)]
    public void EachEdgeOfABoxIsTakenWithinSomePixels(float distance, float turned)
    {
        using var stage = new Stage();
        var box = stage.Add(new BoxVolumeInstance { Size = new Vector3(2048.0f, 1024.0f, 3072.0f), RotationY = turned, RotationX = turned * 0.5f });
        FreeCamera camera = Look(box, distance);
        Span<Vector3> places = stackalloc Vector3[VolumeOutline.EdgeCount];

        for (int i = 0; i < VolumeOutline.EdgeCount; i++)
        {
            (Vector3 from, Vector3 to) = VolumeOutline.GetEdge(box, box.RotationPositionMatrix, i);
            Vector3 middle = Vector3.Lerp(from, to, 0.3f);
            Vector2 pixel = GetPixel(camera, middle);
            Vector2 way = Vector2.Normalize(GetPixel(camera, to) - pixel);
            var across = new Vector2(-way.Y, way.X);

            Assert.IsTrue(HasPlace(places[..Find(box, camera, pixel + (across * 4.0f), places)], middle), $"Edge {i}");
            Assert.IsFalse(HasPlace(places[..Find(box, camera, pixel + (across * 6.0f), places)], middle), $"Edge {i}, too far away");
        }

        bool HasPlace(ReadOnlySpan<Vector3> found, Vector3 expected)
        {
            foreach (Vector3 place in found)
            {
                if (Vector3.Distance(place, expected) < distance * 0.004f)
                    return true;
            }

            return false;
        }
    }

    [TestMethod]
    [DataRow(1500.0f)]
    [DataRow(20000.0f)]
    public void OnlyTheRimOfASphereIsTaken(float distance)
    {
        using var stage = new Stage();
        var sphere = stage.Add(new SphereVolumeInstance { Scale = 16.0f });
        FreeCamera camera = Look(sphere, distance);
        Span<Vector3> places = stackalloc Vector3[VolumeOutline.EdgeCount];

        Assert.IsTrue(VolumeOutline.TryGetRim(sphere, camera.GetPosition(), out VolumeOutline.Rim rim));

        for (int i = 0; i < VolumeOutline.RimSegments; i += 7)
        {
            Vector3 point = rim.GetPoint(i);
            Assert.AreEqual(sphere.Size * 0.5f, Vector3.Distance(point, sphere.WorldPosition), 0.5f, "The rim is on the sphere.");
            Assert.AreEqual(0.0f, Vector3.Dot(Vector3.Normalize(point - sphere.WorldPosition), Vector3.Normalize(point - camera.GetPosition())), 0.001f, "The view only touches it there.");

            Vector2 pixel = GetPixel(camera, point);

            if (pixel.X is < 0.0f or > Width || pixel.Y is < 0.0f or > Height)
                continue;

            Vector2 outward = Vector2.Normalize(pixel - (s_viewport * 0.5f));

            Assert.AreEqual(1, Find(sphere, camera, pixel + (outward * 3.0f), places));
            Assert.AreEqual(1, Find(sphere, camera, pixel - (outward * 3.0f), places));
            Assert.AreEqual(0, Find(sphere, camera, pixel + (outward * 8.0f), places));
            Assert.AreEqual(0, Find(sphere, camera, pixel - (outward * 8.0f), places));
        }

        Assert.AreEqual(0, Find(sphere, camera, s_viewport * 0.5f, places), "The middle belongs to the area.");
        Assert.IsFalse(VolumeOutline.TryGetRim(sphere, sphere.WorldPosition + (Vector3.UnitX * 100.0f), out _), "From inside there is no rim.");
    }

    [TestMethod]
    public void FromInsideALargeBox_OnlyEdgesInFrontAreTaken()
    {
        using var stage = new Stage();
        var box = stage.Add(new BoxVolumeInstance { Size = new Vector3(20000.0f, 4000.0f, 20000.0f) });
        FreeCamera camera = Look(box, 10.0f);
        Span<Vector3> places = stackalloc Vector3[VolumeOutline.EdgeCount];

        // An edge that runs past the viewer, seen near the side of the view where it is still in front.
        Vector3 ahead = Vector3.Normalize(box.WorldPosition - camera.GetPosition());
        int found = 0;

        for (int x = 0; x < Width; x += 5)
        {
            foreach (Vector3 place in places[..Find(box, camera, new Vector2(x, 20.0f), places)])
            {
                Assert.IsTrue(Vector3.Dot(place - camera.GetPosition(), ahead) >= 0.99f);
                Assert.IsTrue(Vector2.Distance(GetPixel(camera, place), new Vector2(x, 20.0f)) <= 5.1f);
                found++;
            }
        }

        Assert.IsTrue(found > 0);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(false, 6000.0f)]
    [DataRow(false, 60000.0f)]
    [DataRow(true, 6000.0f)]
    public void TheOutlineUnderThePointerIsWhite_AndTwoPixelsThickFromEveryDistance(bool isSphere, float distance)
    {
        using var stage = new Stage();
        VolumeInstance volume = isSphere ? new SphereVolumeInstance { Scale = 16.0f } : new BoxVolumeInstance { Size = new Vector3(4096.0f) };
        _ = stage.Add(volume);

        uint[] plain = stage.Draw(volume, distance);
        uint[] lit = stage.Draw(volume, distance, pointed: volume);

        // Along a column a little beside the middle, down from the top edge of the view.
        int[] CountWhite(uint[] picture) => [.. Enumerable.Range(0, Height / 2).Where(y => picture[(y * Width) + (Width / 2) + 7] == 0xFFFFFFFFu)];

        Assert.AreEqual(0, plain.Count(static pixel => pixel == 0xFFFFFFFFu));
        int[] rows = CountWhite(lit);

        Assert.IsTrue(rows.Length > 0, "The outline is lit.");
        Assert.IsTrue(rows.Count(row => row - rows[0] < 8) is 2 or 3, $"White rows: {string.Join(", ", rows)}");
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void TheIconOfASelectedVolumeIsSmall_AndStaysSmallerFarAway()
    {
        using var stage = new Stage();
        var box = stage.Add(new BoxVolumeInstance { Size = new Vector3(4096.0f) });

        int usual = GetIconHeight(4000.0f, 0.0f);

        Assert.IsTrue(usual > 30, $"The usual icon is {usual} pixels high.");
        Assert.AreEqual(24.0f, GetIconHeight(4000.0f, 24.0f), 4.0f);
        Assert.AreEqual(24.0f, GetIconHeight(2500.0f, 24.0f), 4.0f);
        Assert.AreEqual(GetIconHeight(40000.0f, 0.0f), GetIconHeight(40000.0f, 24.0f), "It never grows.");

        // Compared with an icon that is too small to be seen.
        int GetIconHeight(float distance, float size)
        {
            uint[] with = stage.Draw(box, distance, selected: box, iconSize: size);
            uint[] without = stage.Draw(box, distance, selected: box, iconSize: 0.1f);
            int column = Width / 2;
            int[] rows = [.. Enumerable.Range((Height / 2) - 60, 120).Where(y => Enumerable.Range(column - 30, 60).Any(x => Differs(with[(y * Width) + x], without[(y * Width) + x])))];

            return rows.Length == 0 ? 0 : rows[^1] - rows[0] + 1;
        }

        static bool Differs(uint a, uint b)
            => Math.Abs((int)(a & 0xFF) - (int)(b & 0xFF)) + Math.Abs((int)((a >> 8) & 0xFF) - (int)((b >> 8) & 0xFF)) > 12;
    }

    private static FreeCamera Look(VolumeInstance volume, float distance)
    {
        var direction = Vector3.Normalize(new Vector3(0.5f, -0.45f, 0.8f));
        return new FreeCamera(volume.WorldPosition - (direction * distance), -MathF.Asin(direction.Y), MathF.Atan2(direction.X, direction.Z), -1.57f, 1.57f, 1.0f);
    }

    private static Vector2 GetPixel(FreeCamera camera, Vector3 position)
    {
        Vector4 clip = Vector4.Transform(position, camera.GetViewProjectionMatrix(Width, Height));
        return new Vector2((clip.X / clip.W) + 1.0f, 1.0f - (clip.Y / clip.W)) * s_viewport * 0.5f;
    }

    private static int Find(VolumeInstance volume, FreeCamera camera, Vector2 pixel, Span<Vector3> places)
    {
        Matrix4x4 matrix = camera.GetViewProjectionMatrix(Width, Height);
        Vector3 eye = camera.GetPosition();

        Assert.IsTrue(Matrix4x4.Invert(matrix, out Matrix4x4 inverse));
        Vector4 far = Vector4.Transform(new Vector4((pixel.X / Width * 2.0f) - 1.0f, 1.0f - (pixel.Y / Height * 2.0f), 0.5f, 1.0f), inverse);
        var ray = new Ray(eye, Vector3.Normalize((new Vector3(far.X, far.Y, far.Z) / far.W) - eye));

        return new VolumeOutline(matrix, eye, s_viewport).FindPlaces(volume, ray, pixel, 5.0f, places);
    }

    private sealed class Stage : IDisposable
    {
        private readonly Level _level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        private IRhiDevice? _device;
        private LevelRenderer? _renderer;
        private OffscreenSurface? _surface;

        public T Add<T>(T volume) where T : VolumeInstance
        {
            // Far above the room, with nothing behind it.
            volume.Position = new Vector3(0.0f, 300000.0f, 0.0f);
            _ = _level.Rooms[0].AddObject(_level, volume);
            return volume;
        }

        public uint[] Draw(VolumeInstance target, float distance, VolumeInstance? selected = null, VolumeInstance? pointed = null, float iconSize = 0.0f)
        {
            _device ??= CreateDevice();
            _renderer ??= new LevelRenderer(_device, new WadSceneGeometry());
            _surface ??= new OffscreenSurface(_device, Width, Height, antialias: false);

            Room room = _level.Rooms[0];
            FreeCamera camera = Look(target, distance);
            var scene = new RenderScene(_level, camera, new System.Drawing.Size(Width, Height), camera.GetViewProjectionMatrix(Width, Height), room, default, default, default,
                new SectorColoringInfo(ColorScheme.Default), false, false, false, false, false, false, false, false, false, false, false, EditorMode.Geometry, 16.0f,
                highlighted: HighlightedObjects.Create(selected), selectionTint: new Vector4(0.8f, 0.8f, 0.1f, 1.0f), showVolumes: true, volumeColor: new Vector4(0.2f, 0.2f, 0.6f, 1.0f),
                selectedVolumeIconSize: iconSize, pointedObject: pointed);

            return [.. MemoryMarshal.Cast<byte, uint>(_surface.Draw(new Vector4(0.0f, 0.0f, 0.0f, 1.0f), commands => _renderer.RenderFrame(commands, scene, [room])))];
        }

        public void Dispose()
        {
            _surface?.Dispose();
            _renderer?.Dispose();
            _device?.Dispose();
        }
    }
}
