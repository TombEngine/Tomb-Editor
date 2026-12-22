using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

[TestClass]
[TestCategory("LevelRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class ServiceMarkerTests
{
    [TestMethod]
    public void SelectedSoundRangeTracksCatalogChangesInSectorUnits()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var source = new SoundSourceInstance { Position = room.GetLocalCenter(), SoundId = 42 };
        room.AddObject(level, source);

        // Sorting moves the selected icon past this source, whose range must stay hidden.
        room.AddObject(level, new SoundSourceInstance
        {
            Position = source.Position - Vector3.UnitX * Level.SectorSizeUnit,
            SoundId = 42
        });

        var directory = Directory.CreateTempSubdirectory();

        try
        {
            var path = Path.Combine(directory.FullName, "sounds.xml");
            WadSounds.SaveToXml(path, new WadSounds([new WadSoundInfo(42) { RangeInSectors = 1 }]));
            level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(level.Settings, path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }

        const int Size = 257;
        var eye = source.WorldPosition - Vector3.UnitZ * 4096.0f;
        var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateOrthographicLeftHanded(8192, 8192, 1, 10000);
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new ServiceObjectRenderer(device);
            using var surface = new OffscreenSurface(device, Size, Size);

            int Radius(bool selected)
            {
                var selection = selected ? HighlightedObjects.Create(source) : null;
                var pixels = surface.Draw(Vector4.Zero, commands =>
                {
                    var overlay = renderer.Render(commands, [room], level, projection, eye, selection,
                        new Vector4(0, 1, 0, 1), true, true, true, false, true, false, Vector4.One);
                    overlay.Draw(commands);
                });
                int radius = 0;

                for (int y = 0; y < Size; y++)
                {
                    for (int x = Size / 2 + 10; x < Size; x++)
                    {
                        if (pixels[(y * Size + x) * 4 + 1] > 0)
                            radius = Math.Max(radius, x - Size / 2);
                    }
                }

                return radius;
            }

            Assert.AreEqual(0, Radius(false));
            Assert.AreEqual(32.0, Radius(true), 1.0);
            var info = level.Settings.SoundCatalogs[0].Sounds.SoundInfos.Single();
            info.RangeInSectors = 2;
            Assert.AreEqual(64.0, Radius(true), 1.0);
            info.RangeInSectors = 0;
            Assert.AreEqual(0, Radius(true));
            source.SoundId = 99;
            Assert.AreEqual(0, Radius(true));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(0, 60, 90, 36, 109)]
    [DataRow(90, 0, 25, 32, 64)]
    public void SpotLightRimsPreserveDirectionAndScale(int yaw, int innerAngle, int outerAngle, int innerExtent, int outerExtent)
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var light = new LightInstance(LightType.Spot)
        {
            Position = room.GetLocalCenter(),
            InnerRange = 1,
            OuterRange = 2,
            RotationY = yaw,
            InnerAngle = innerAngle,
            OuterAngle = outerAngle
        };
        room.AddObject(level, light);
        var eye = light.WorldPosition - Vector3.UnitZ * 4096.0f;
        var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateOrthographicLeftHanded(8192, 8192, 1, 10000);
        using var device = CreateDevice();
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, 257, 257);
        var pixels = surface.Draw(Vector4.Zero, commands =>
        {
            var overlay = renderer.Render(commands, [room], level, projection, eye, HighlightedObjects.Create(light),
                new Vector4(1, 0, 0, 1), true, true, true, true, true, false, Vector4.One);
            overlay.Draw(commands);
        });

        int Radius(int channel)
        {
            int radius = 0;

            for (int i = channel; i < pixels.Length; i += 4)
            {
                if (pixels[i] > 0)
                {
                    // Measure the upright rim vertically and the side view along the beam.
                    int coordinate = yaw == 0 ? i / 4 / 257 : i / 4 % 257;
                    radius = Math.Max(radius, Math.Abs(coordinate - 128));
                }
            }

            return radius;
        }

        Assert.AreEqual((double)innerExtent, Radius(1), 1.0);
        Assert.AreEqual((double)outerExtent, Radius(0), 1.0);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void FogBulbsShowOnlyTheOuterRangeWhilePointLightsShowBoth()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var light = new LightInstance(LightType.Point) { Position = room.GetLocalCenter(), InnerRange = 1, OuterRange = 2 };
        room.AddObject(level, light);
        var eye = light.WorldPosition - Vector3.UnitZ * 4096.0f;
        var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateOrthographicLeftHanded(8192, 8192, 1, 10000);
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new ServiceObjectRenderer(device);
            using var surface = new OffscreenSurface(device, 257, 257);

            (bool Inner, bool Outer) Ranges(bool enabled)
            {
                var pixels = surface.Draw(Vector4.Zero, commands =>
                {
                    var overlay = renderer.Render(commands, [room], level, projection, eye, HighlightedObjects.Create(light),
                        new Vector4(1, 0, 0, 1), true, true, true, enabled, true, false, Vector4.One);
                    overlay.Draw(commands);
                });
                bool green = false;
                bool blue = false;

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    green |= pixels[i + 1] > 0;
                    blue |= pixels[i] > 0;
                }

                return (green, blue);
            }

            Assert.AreEqual((true, true), Ranges(true));
            light.Type = LightType.FogBulb;
            Assert.AreEqual((false, true), Ranges(true));
            Assert.AreEqual((false, false), Ranges(false));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void RotatedSolidMarkerKeepsVisibleCornersBeyondViewportAndDepthPlanes()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var marker = new FlybyCameraInstance { Position = room.GetLocalCenter(), RotationY = 45.0f };
        room.AddObject(level, marker);

        using var device = CreateDevice();
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, 128, 128);

        bool Visible(float x, float depth)
        {
            var eye = marker.WorldPosition - new Vector3(x, 0.0f, depth);
            var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateOrthographicLeftHanded(256, 256, 1, 1000);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, false, false, false, Vector4.One));
            return pixels.AsSpan().ContainsAnyExcept((byte)0);
        }

        Assert.IsTrue(Visible(294.0f, 500.0f));
        Assert.IsTrue(Visible(0.0f, 1160.0f));
        Assert.IsTrue(Visible(0.0f, -160.0f));
        Assert.IsFalse(Visible(400.0f, 500.0f));
        Assert.IsFalse(Visible(0.0f, 1300.0f));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void CameraMarkerRemainsVisibleUntilItsLastEdgeLeavesTheViewport()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var camera = new CameraInstance { Position = room.GetLocalCenter() };
        room.AddObject(level, camera);

        using var device = CreateDevice();
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, 256, 128);
        var origin = camera.WorldPosition - Vector3.UnitZ * 1024.0f;

        bool Visible(float x, float y)
        {
            var eye = origin + new Vector3(x, y, 0.0f);
            var projection = Matrix4x4.CreateTranslation(-eye) *
                Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(MathF.PI / 2.0f, 2.0f, 1.0f, 10000.0f);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, false, true, false, Vector4.One, viewportHeight: 128));
            return pixels.AsSpan().ContainsAnyExcept((byte)0);
        }

        foreach (float sign in new[] { -1.0f, 1.0f })
        {
            Assert.IsTrue(Visible(sign * 2064.0f, 0.0f));
            Assert.IsTrue(Visible(0.0f, sign * 1040.0f));
            Assert.IsFalse(Visible(sign * 2560.0f, 0.0f));
            Assert.IsFalse(Visible(0.0f, sign * 1536.0f));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void EqualDepthFlybyIconsKeepTheirOrderWhenOtherMarkersEnterTheView()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var center = room.GetLocalCenter();
        var side = center + Vector3.UnitX * 2048.0f;
        room.AddObject(level, new CameraInstance { Position = side });
        room.AddObject(level, new FlybyCameraInstance { Position = center, Sequence = 1 });
        room.AddObject(level, new FlybyCameraInstance { Position = center, Sequence = 2 });

        var eye = room.WorldPos + center - Vector3.UnitZ * 4096.0f;
        var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateOrthographicLeftHanded(8192, 8192, 1, 10000);
        using var device = CreateDevice();
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, 256, 256);

        byte[] Draw() => surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
            eye, null, Vector4.One, true, true, true, false, true, false, Vector4.One, viewportHeight: 256));

        var original = Draw();

        for (int i = 0; i < 24; i++)
            room.AddObject(level, new CameraInstance { Position = side + Vector3.UnitY * (i * 64.0f) });

        // A more distant marker forces a depth sort while leaving the center unobstructed.
        room.AddObject(level, new CameraInstance { Position = side + Vector3.UnitZ * 512.0f });
        var crowded = Draw();
        bool visible = false;

        for (int y = 96; y < 160; y++)
        {
            int offset = (y * 256 + 96) * 4;
            var row = original.AsSpan(offset, 64 * 4);
            visible |= row.ContainsAnyExcept((byte)0);
            Assert.IsTrue(row.SequenceEqual(crowded.AsSpan(offset, row.Length)));
        }

        Assert.IsTrue(visible);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void ServiceIconScreenSizeIsIndependentOfPerspectiveFieldOfView()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var camera = new CameraInstance { Position = room.GetLocalCenter() };
        room.AddObject(level, camera);

        using var device = CreateDevice();
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, 320, 240);

        int Width(float fieldOfView, float distance)
        {
            var eye = camera.WorldPosition - Vector3.UnitZ * distance;
            var projection = Matrix4x4.CreateTranslation(-eye) *
                Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(fieldOfView, 320.0f / 240, 1, 10000);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, false, true, false, Vector4.One, viewportHeight: 240));
            int left = 320;
            int right = -1;

            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 1] == 0)
                    continue;

                int x = i / 4 % 320;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
            }

            return right - left + 1;
        }

        int width = Width(0.7f, 1600);
        Assert.IsTrue(width > 0);
        Assert.AreEqual(width, Width(1.6f, 1600), 2);
        Assert.AreEqual(width, 2 * Width(0.7f, 3200), 5);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void ServiceIconDetailTracksDistanceRelativeToViewportHeight()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var camera = new CameraInstance { Position = room.GetLocalCenter() };
        room.AddObject(level, camera);

        using var device = CreateDevice();
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, 120, 120);

        // Hold the projected size fixed to isolate changes in the sampled image.
        byte[] Draw(float distance, int height)
        {
            var eye = camera.WorldPosition - Vector3.UnitZ * distance;
            var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateOrthographicLeftHanded(512, 512, 1, 20000);
            return surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, false, true, false, Vector4.One, viewportHeight: height));
        }

        var previous = Draw(400, 120);

        for (int step = 1; step <= 4; step++)
        {
            var pixels = Draw(step * 1024, 120);
            Assert.IsTrue(pixels.AsSpan().ContainsAnyExcept((byte)0));
            CollectionAssert.AreNotEqual(previous, pixels);
            CollectionAssert.AreEqual(pixels, Draw(step * 2048, 240));
            previous = pixels;
        }

        CollectionAssert.AreEqual(previous, Draw(16000, 120));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void IconsFadeAsCameraApproaches()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var camera = new CameraInstance { Position = room.GetLocalCenter() };
        room.AddObject(level, camera);

        using var device = CreateDevice();
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, 129, 129);

        int Brightness(float distance)
        {
            var eye = camera.WorldPosition - Vector3.UnitZ * distance;
            var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateOrthographicLeftHanded(512, 512, 1, 5000);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, false, true, false, Vector4.One));
            int green = 0;

            for (int i = 1; i < pixels.Length; i += 4)
                green += pixels[i];

            return green;
        }

        int far = Brightness(1000.0f);
        int near = Brightness(128.0f);
        Assert.AreEqual(far, Brightness(512.0f));
        Assert.IsTrue(near > 0 && near < far);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(LightType.Point)]
    [DataRow(LightType.Spot)]
    public void DynamicShadowIndicatorOnlyDarkensEligibleTombEngineLightIcons(LightType type)
    {
        const int size = 129;
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var light = new LightInstance(type) { Position = room.GetLocalCenter() };
        room.AddObject(level, light);
        var eye = light.WorldPosition - Vector3.UnitZ * 1000.0f;
        var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(
            2.0f * MathF.Atan(0.5f), 1.0f, 1.0f, 5000.0f);

        using var device = CreateDevice();
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, size, size);

        byte[] Draw(TRVersion.Game game, bool shadows)
        {
            level.Settings.GameVersion = game;
            light.CastDynamicShadows = shadows;
            return surface.Draw(Vector4.One, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, false, true, false, Vector4.One));
        }

        var plain = Draw(TRVersion.Game.TombEngine, false);
        CollectionAssert.AreEqual(plain, Draw(TRVersion.Game.TR4, true));
        var shaded = Draw(TRVersion.Game.TombEngine, true);
        int darker = 0;

        for (int i = 0; i < plain.Length; i += 4)
        {
            if (shaded[i] < plain[i])
                darker++;
        }

        Assert.IsTrue(darker > 0);

        light.Type = LightType.FogBulb;
        CollectionAssert.AreEqual(Draw(TRVersion.Game.TombEngine, false), Draw(TRVersion.Game.TombEngine, true));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void SolidMarkerPixelsMatchPickBounds(bool light, bool rotated)
    {
        const int size = 129;
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        PositionBasedObjectInstance marker = light
            ? new LightInstance(LightType.Point)
            : new FlybyCameraInstance { RotationY = rotated ? 45.0f : 0.0f };
        marker.Position = room.GetLocalCenter();
        room.AddObject(level, marker);
        var eye = marker.WorldPosition - Vector3.UnitZ * 1000.0f;
        var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(
            2.0f * MathF.Atan(0.5f), 1.0f, 1.0f, 5000.0f);

        var device = CreateDevice();

        using (device)
        {
            using var renderer = new ServiceObjectRenderer(device);
            using var surface = new OffscreenSurface(device, size, size);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, true, false, false, Vector4.One));

            Check(64, 64, true);
            Check(79, 79, !light);
            Check(85, 64, rotated);
            Check(88, 64, false);

            void Check(int x, int y, bool expected)
            {
                var ray = Ray.GetPickRay(new Vector2(x + 0.5f, y + 0.5f), projection, size, size);
                Assert.AreEqual(expected, ServiceMarker.TryPick(ray, marker, out _));
                Assert.AreEqual(expected, BitConverter.ToUInt32(pixels, (y * size + x) * 4) != 0);
            }
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FlybyMarkersAreBlueUntilTheirSequenceIsSelected(bool useSprites)
    {
        const int size = 129;
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var marker = new FlybyCameraInstance { Position = room.GetLocalCenter(), Sequence = 3 };
        room.AddObject(level, marker);
        var eye = marker.WorldPosition - Vector3.UnitZ * 1000.0f;
        var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(
            2.0f * MathF.Atan(0.5f), 1.0f, 1.0f, 5000.0f);
        var hue = MathC.GetRandomColorByIndex(marker.Sequence, 32, 0.7f);
        Assert.IsTrue(hue.X > 0.1f || hue.Y > 0.1f, "The hue of the sequence must not be blue for this test.");

        var device = CreateDevice();

        using (device)
        {
            using var renderer = new ServiceObjectRenderer(device);
            using var surface = new OffscreenSurface(device, size, size);

            (int Red, int Green, int Blue) Sum(int selectedSequence)
            {
                var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
                    eye, null, Vector4.One, true, true, true, true, useSprites, false, Vector4.One, selectedFlybySequence: selectedSequence));
                int red = 0, green = 0, blue = 0;

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    blue += pixels[i];
                    green += pixels[i + 1];
                    red += pixels[i + 2];
                }

                return (red, green, blue);
            }

            var other = Sum(marker.Sequence + 1);
            Assert.IsTrue(other.Blue > 0);
            Assert.AreEqual(0, other.Red + other.Green);

            var own = Sum(marker.Sequence);
            Assert.IsTrue(own.Red + own.Green > 0);
        }

        AssertNoValidationErrors(device);
    }
}
