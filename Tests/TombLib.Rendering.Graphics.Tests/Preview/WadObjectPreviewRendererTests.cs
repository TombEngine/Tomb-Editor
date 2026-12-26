using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Graphics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombLib.Rendering.Graphics.Tests.Preview;

[TestClass]
[TestCategory("PreviewRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class WadObjectPreviewRendererTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AdditiveBonesCompositeOverOpaqueGeometryRegardlessOfQueueOrder(bool skin)
    {
        using var device = CreateDevice();
        using var viewport = new WadViewportRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65);
        var renderer = viewport.Objects;
        var additive = CreateRedVertexMesh();
        var polygon = additive.Polys[0];
        polygon.Texture.BlendMode = BlendMode.Additive;
        additive.Polys[0] = polygon;
        var opaque = CreateRedVertexMesh();
        opaque.VertexColors = [Vector3.One, Vector3.One, Vector3.One];
        var green = ImageC.CreateNew(4, 4);

        for (int y = 0; y < green.Height; y++)
        {
            for (int x = 0; x < green.Width; x++)
                green.SetPixel(x, y, 0, 255, 0, 255);
        }

        polygon = opaque.Polys[0];
        polygon.Texture.Texture = new WadTexture(green);
        opaque.Polys[0] = polygon;
        var front = Matrix4x4.CreateTranslation(0, 0, -0.2f);
        var back = Matrix4x4.CreateTranslation(0, 0, 0.2f);

        uint Center(bool additiveFirst)
        {
            var pixels = surface.Draw(Vector4.Zero, commands =>
            {
                renderer.BeginMeshBatch();

                if (additiveFirst)
                    renderer.QueueMesh(additive, front, new Vector4(1, 0, 0, 1));

                if (!skin)
                    renderer.QueueMesh(opaque, Matrix4x4.Identity);

                // The white face behind the opaque surface must not contribute.
                renderer.QueueMesh(additive, back, new Vector4(1, 1, 1, 1));
                renderer.QueueMesh(additive, Matrix4x4.CreateTranslation(0, 0, -0.1f), new Vector4(0, 0, 0.4f, 1));

                if (!additiveFirst)
                    renderer.QueueMesh(additive, front, new Vector4(1, 0, 0, 1));

                if (skin)
                    renderer.RenderSkin(commands, opaque, Matrix4x4.Identity, [Matrix4x4.Identity]);
                else
                    renderer.FlushMeshBatch(commands, Matrix4x4.Identity);
            });

            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(0xFFFF66u, Center(false));
        Assert.AreEqual(0xFFFF66u, Center(true));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void SpritePipelineFollowsTheActualAttachmentFormatAcrossPasses()
    {
        using var device = CreateDevice();
        using var renderer = new WadObjectPreviewRenderer(device);
        var sprite = new WadTexture(ImageC.Red);
        var pixels = new byte[32 * 32 * 4];
        var pass = new PassDesc
        {
            ViewportWidth = 32,
            ViewportHeight = 32,
            ColorAttachments = new TextureHandle[1],
            ColorLoadOps = [LoadOp.Clear],
            ColorStoreOps = [StoreOp.Store],
            ClearColors = [Vector4.Zero],
            DepthLoadOp = LoadOp.Clear,
            DepthStoreOp = StoreOp.DontCare,
            ClearDepth = 1.0f,
            DepthAttachment = device.CreateTexture(new TextureDesc(TextureKind.Texture2D, 32, 32,
                Format.D24_UNorm_S8_UInt, TextureBindFlags.DepthStencil), [])
        };

        foreach (var format in new[] { Format.B8G8R8A8_UNorm, Format.R8G8B8A8_UNorm, Format.B8G8R8A8_UNorm })
        {
            var color = device.CreateTexture(new TextureDesc(TextureKind.Texture2D, 32, 32, format, TextureBindFlags.RenderTarget), []);
            pass.ColorAttachments[0] = color;
            device.DrawAndReadFrames(pass, 1, (commands, _) => renderer.RenderSprite(commands, sprite, 32, 32), pixels);
            device.Destroy(color);

            int red = format == Format.R8G8B8A8_UNorm ? 0 : 2;
            Assert.AreEqual(255, pixels[(16 * 32 + 16) * 4 + red]);
            AssertNoValidationErrors(device);
        }

        device.Destroy(pass.DepthAttachment);
    }

    private static WadMesh CreateRedVertexMesh()
    {
        var white = ImageC.CreateNew(4, 4);
        white.ToByteArray().AsSpan().Fill(byte.MaxValue);
        var mesh = new WadMesh
        {
            LightingType = WadMeshLightingType.VertexColors,
            VertexPositions = [new(-1, -1, 0.5f), new(1, -1, 0.5f), new(0, 1, 0.5f)],
            VertexColors = [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]
        };
        mesh.Polys.Add(new WadPolygon
        {
            Shape = WadPolygonShape.Triangle,
            Index1 = 1,
            Index2 = 2,
            Texture = new TextureArea
            {
                DoubleSided = true,
                Texture = new WadTexture(white),
                TexCoord1 = Vector2.UnitX,
                TexCoord2 = Vector2.UnitY
            }
        });

        return mesh;
    }

    [TestMethod]
    public void WireframeDrawsOnlyTheTexturedEdgesInTheTintAndSolidDrawingFillsAgain()
    {
        using var device = CreateDevice();

        if (!device.Capabilities.SupportsWireframe)
            Assert.Inconclusive("The device cannot rasterize wireframes.");

        using var renderer = new WadObjectPreviewRenderer(device) { AlphaTest = false };
        using var surface = new OffscreenSurface(device, 65, 65, antialias: false);
        var mesh = CreateRedVertexMesh();
        var model = Matrix4x4.CreateScale(0.5f, 0.5f, 1.0f);

        byte[] Draw(bool wireframe)
        {
            renderer.Wireframe = wireframe;
            return surface.Draw(Vector4.Zero, commands =>
            {
                renderer.BeginMeshBatch();
                renderer.QueueMesh(mesh, model, new Vector4(0.5f, 0.5f, 0.5f, 1.0f));
                renderer.FlushMeshBatch(commands, Matrix4x4.Identity);
            });
        }

        static uint At(byte[] pixels, int x, int y)
            => BitConverter.ToUInt32(pixels, (y * 65 + x) * 4) & 0xFFFFFF;

        var wire = Draw(true);
        Assert.AreEqual(0u, At(wire, 32, 32), "the inside of the face stays empty");

        // The bottom edge lies on row 48 or 49, depending on the rasterization rules of the backend.
        uint edge = At(wire, 32, 48) | At(wire, 32, 49);
        Assert.IsTrue(edge is >= 0x7F7F7F and <= 0x808080 && (edge & 0xFF) == ((edge >> 16) & 0xFF), $"edge {edge:X6}");

        Assert.AreNotEqual(0u, At(Draw(false), 32, 32), "solid drawing fills the face");
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void FittingSinglePreviewUsesOnlyDrawableFacesWithoutPackingTextures()
    {
        using var device = CreateDevice();
        using var renderer = new WadObjectPreviewRenderer(device) { SingleObjectPreview = true };
        var mesh = CreateRedVertexMesh();
        mesh.VertexPositions.Add(new Vector3(700.0f));
        mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Triangle, Index0 = 3, Index1 = 1, Index2 = 99 });
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var moveable = new WadMoveable(new WadMoveableId(1));
        moveable.Bones.Add(new WadBone { Mesh = mesh });

        Assert.IsNotNull(renderer.CreateCamera(item, 50.0f));
        Assert.IsTrue(renderer.TryGetBounds(moveable, out var before));
        Assert.AreEqual(new Vector3(1.0f, 1.0f, 0.5f), before.Maximum);
        Assert.IsFalse(renderer.HasPackedTextures);

        using var surface = new OffscreenSurface(device, 65, 65);
        surface.Draw(Vector4.Zero, commands => renderer.Render(commands, moveable, Matrix4x4.Identity));
        Assert.IsTrue(renderer.HasPackedTextures);
        Assert.IsTrue(renderer.TryGetBounds(moveable, out var after));
        Assert.AreEqual(before.Minimum, after.Minimum);
        Assert.AreEqual(before.Maximum, after.Maximum);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void SinglePreviewRebuildsAnObjectEditedWhileAnotherObjectWasVisible()
    {
        using var device = CreateDevice();
        using var renderer = new WadObjectPreviewRenderer(device) { SingleObjectPreview = true };
        using var surface = new OffscreenSurface(device, 65, 65);
        var mesh = CreateRedVertexMesh();
        var first = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var second = new WadStatic(new WadStaticId(2)) { Mesh = mesh.Clone() };

        uint Center(IWadObject item)
        {
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, item, Matrix4x4.Identity));
            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4);
        }

        Assert.AreEqual(0xFFFFFFFFu, Center(first));
        Assert.AreEqual(0xFFFFFFFFu, Center(second));

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexPositions[i] += Vector3.UnitX * 4.0f;

        Assert.IsTrue(renderer.TryGetBounds(first, out var bounds));
        Assert.AreEqual(4.0f, bounds.Center.X);
        Assert.AreEqual(0u, Center(first));
        Assert.AreEqual(0xFFFFFFFFu, Center(second));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void ObjectPreviewsShowTheUntintedTextureForStaticsAndMoveables()
    {
        var mesh = CreateRedVertexMesh();
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var moveable = new WadMoveable(new WadMoveableId(1));
        moveable.Bones.Add(new WadBone { Mesh = mesh });
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 65, 65);

            uint Center(IWadObject model)
            {
                var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, model, Matrix4x4.Identity));
                return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4);
            }

            Assert.AreEqual(0xFFFFFFFFu, Center(item));
            Assert.AreEqual(0xFFFFFFFFu, Center(moveable));

            var incomplete = new WadMoveable(new WadMoveableId(2))
            {
                Skin = new WadMesh
                {
                    VertexPositions = [Vector3.Zero],
                    Polys = [new WadPolygon { Shape = WadPolygonShape.Triangle }]
                }
            };
            var rigid = mesh.Clone();
            rigid.Hidden = true;
            incomplete.Bones.Add(new WadBone { Mesh = rigid });
            Assert.AreEqual(0xFFFFFFFFu, Center(incomplete));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void EditorLightingSwitchesBetweenClassicLuminanceTenColorsAndUnlitAnimation()
    {
        var mesh = CreateRedVertexMesh();
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 65, 65);

            uint Center(bool skin = false)
            {
                var pixels = surface.Draw(Vector4.Zero, commands =>
                {
                    if (skin)
                    {
                        renderer.RenderSkin(commands, mesh, Matrix4x4.Identity, [Matrix4x4.Identity]);
                        return;
                    }

                    renderer.BeginMeshBatch();
                    renderer.QueueLitMesh(mesh, Matrix4x4.Identity);
                    renderer.FlushMeshBatch(commands, Matrix4x4.Identity);
                });
                return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4);
            }

            Assert.AreEqual(0xFFFF0000u, Center());
            renderer.UseVertexLuminance = true;
            Assert.AreEqual(0xFF363636u, Center());
            renderer.UseVertexLuminance = false;
            Assert.AreEqual(0xFFFF0000u, Center());
            Assert.AreEqual(0xFFFFFFFFu, Center(skin: true));
            mesh.LightingType = WadMeshLightingType.Normals;
            Assert.AreEqual(0xFFFFFFFFu, Center());
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void RepeatedLightingEditsMatchRebuiltQuadColorsAndPreserveBounds()
    {
        var mesh = CreateRedVertexMesh();
        mesh.VertexPositions = [new(-1, -1, 0.5f), new(1, -1, 0.5f), new(1, 1, 0.5f), new(-1, 1, 0.5f)];
        mesh.VertexColors.Add(Vector3.UnitX);
        var quad = mesh.Polys[0];
        quad.Shape = WadPolygonShape.Quad;
        quad.Index3 = 3;
        quad.Texture.TexCoord2 = new Vector2(4, 4);
        quad.Texture.TexCoord3 = new Vector2(0, 4);
        mesh.Polys[0] = quad;

        using var device = CreateDevice();
        using var renderer = new WadObjectPreviewRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65);

        byte[] Draw(bool relight) => surface.Draw(Vector4.Zero, commands =>
        {
            renderer.BeginMeshBatch();

            if (relight)
                renderer.UpdateDeformation(commands, mesh, colorsOnly: true);

            renderer.QueueLitMesh(mesh, Matrix4x4.Identity);
            renderer.FlushMeshBatch(commands, Matrix4x4.Identity);
        });

        var red = Draw(false);
        mesh.VertexColors = [Vector3.UnitY, Vector3.UnitZ, Vector3.One, Vector3.UnitX];
        var firstEdit = Draw(true);
        Assert.IsFalse(red.AsSpan().SequenceEqual(firstEdit));

        // The middle of the WAD diagonal interpolates blue and red with no green.
        int center = (32 * 65 + 32) * 4;
        Assert.AreEqual(0, (int)firstEdit[center + 1]);
        Assert.AreEqual(128, (int)firstEdit[center], 1);
        Assert.AreEqual(128, (int)firstEdit[center + 2], 1);

        mesh.VertexColors.Reverse();
        var secondEdit = Draw(true);
        Assert.IsFalse(firstEdit.AsSpan().SequenceEqual(secondEdit));
        Assert.IsTrue(renderer.TryGetMeshBounds(mesh, out var bounds));
        Assert.AreEqual(mesh.CalculateBoundingBox(), bounds);

        renderer.InvalidateMesh(mesh);
        CollectionAssert.AreEqual(secondEdit, Draw(false));

        mesh.VertexColors[1] = Vector3.UnitY * 2.0f;
        mesh.VertexColors[3] = Vector3.Zero;
        var bright = Draw(true);
        Assert.AreEqual(255, (int)bright[center + 1]);
        renderer.InvalidateMesh(mesh);
        CollectionAssert.AreEqual(bright, Draw(false));

        mesh.VertexColors[1] = Vector3.UnitZ * 8.0f;
        mesh.VertexColors[3] = Vector3.Zero;
        var extended = Draw(true);
        // Sample close to the unlit corner so even an 8x highlight stays below saturation.
        int edge = (5 * 65 + 5) * 4;
        Assert.AreEqual(173, (int)extended[edge], 2);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void BonePickingRespectsTheRenderedFaceOrientation(bool skin, bool doubleSided)
    {
        var mesh = CreateRedVertexMesh();
        var face = mesh.Polys[0];
        face.Texture.DoubleSided = doubleSided;
        mesh.Polys[0] = face;
        var actor = new WadMoveable(new WadMoveableId(1));
        actor.Bones.Add(new WadBone { Mesh = mesh });
        var pose = new AnimationPose(actor);

        using var device = CreateDevice();
        using var viewport = new WadViewportRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65, antialias: false);

        foreach (bool reflected in new[] { false, true })
        {
            var transform = Matrix4x4.CreateScale(reflected ? -1.0f : 1.0f, 1.0f, 1.0f);
            pose.AnimationTransforms[0] = transform;
            viewport.Begin();
            var pixels = surface.Draw(Vector4.Zero, commands =>
            {
                if (skin)
                {
                    viewport.DrawSkin(commands, mesh, pose, Matrix4x4.Identity, true);
                }
                else
                {
                    viewport.Objects.QueueMesh(mesh, transform);
                    viewport.Objects.FlushMeshBatch(commands, Matrix4x4.Identity);
                }
            });

            var ray = new Ray(Vector3.Zero, Vector3.UnitZ);
            float nearest = 1.0f;
            bool picked = skin
                ? viewport.PickSkinBone(ray, ref nearest) == 0
                : viewport.Objects.TryPickMesh(mesh, transform, ray, ref nearest);
            bool visible = pixels[(32 * 65 + 32) * 4 + 3] != 0;
            Assert.AreEqual(doubleSided || reflected, visible, "Draw orientation");
            Assert.AreEqual(visible, picked, "Hit orientation");
            Assert.AreEqual(visible ? 0.5f : 1.0f, nearest, 0.0001f);
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void SkinAndRigidPickingFollowVisibleTexelsAcrossFilterChanges()
    {
        var mesh = CreateRedVertexMesh();
        var face = mesh.Polys[0];
        face.Texture.TexCoord1 = new Vector2(4, 0);
        face.Texture.TexCoord2 = new Vector2(2, 4);
        var image = ImageC.CreateNew(4, 4);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.SetPixel(x, y, 255, 255, 255, x < 2 ? (byte)255 : (byte)0);
        }

        face.Texture.Texture = new WadTexture(image);
        mesh.Polys[0] = face;
        var actor = new WadMoveable(new WadMoveableId(1));
        actor.Bones.Add(new WadBone { Mesh = mesh });
        var pose = new AnimationPose(actor);

        using var device = CreateDevice();
        using var viewport = new WadViewportRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65, antialias: false);

        void Check(bool skin, bool bilinear, bool alphaTest, bool visible)
        {
            viewport.Objects.Bilinear = bilinear;
            viewport.Objects.AlphaTest = alphaTest;
            viewport.Begin();
            var pixels = surface.Draw(Vector4.Zero, commands =>
            {
                if (skin)
                {
                    viewport.DrawSkin(commands, mesh, pose, Matrix4x4.Identity, false);
                }
                else
                {
                    viewport.Objects.QueueMesh(mesh, Matrix4x4.Identity);
                    viewport.Objects.FlushMeshBatch(commands, Matrix4x4.Identity);
                }
            });

            const int x = 36;
            var ray = new Ray(new Vector3((x - 32) / 32.5f, 0, 0), Vector3.UnitZ);
            float nearest = 1.0f;
            bool picked = skin
                ? viewport.PickSkinBone(ray, ref nearest) == 0
                : viewport.Objects.TryPickMesh(mesh, Matrix4x4.Identity, ray, ref nearest);

            Assert.AreEqual(visible, pixels[(32 * 65 + x) * 4 + 2] != 0);
            Assert.AreEqual(visible, picked);
            Assert.AreEqual(visible ? 0.5f : 1.0f, nearest, 0.0001f);
        }

        foreach (bool skin in new[] { false, true })
        {
            Check(skin, false, true, false);
            Check(skin, true, true, true);
            Check(skin, false, false, true);
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void SkinAndRigidMeshShareTheSelectedTextureFilter()
    {
        using var device = CreateDevice();
        using var viewport = new WadViewportRenderer(device);
        using var surface = new OffscreenSurface(device, 64, 64);
        var renderer = viewport.Objects;
        var mesh = CreateRedVertexMesh();
        var image = ImageC.CreateNew(4, 4);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.SetPixel(x, y, (byte)(x < 2 ? 255 : 0), 0, 0);
        }

        var polygon = mesh.Polys[0];
        polygon.Texture.Texture = new WadTexture(image);
        polygon.Texture.TexCoord1 = new Vector2(4, 0);
        polygon.Texture.TexCoord2 = new Vector2(2, 4);
        mesh.Polys[0] = polygon;

        byte[] Draw(bool skin) => surface.Draw(Vector4.Zero, commands =>
        {
            if (skin)
            {
                renderer.RenderSkin(commands, mesh, Matrix4x4.Identity, [Matrix4x4.Identity]);
                return;
            }

            renderer.BeginMeshBatch();
            renderer.QueueMesh(mesh, Matrix4x4.Identity);
            renderer.FlushMeshBatch(commands, Matrix4x4.Identity);
        });

        renderer.Bilinear = false;
        var nearest = Draw(false);
        CollectionAssert.AreEqual(nearest, Draw(true));
        renderer.Bilinear = true;
        var filtered = Draw(false);
        CollectionAssert.AreNotEqual(nearest, filtered);
        CollectionAssert.AreEqual(filtered, Draw(true));

        renderer.Bilinear = false;
        CollectionAssert.AreEqual(nearest, Draw(false));
        CollectionAssert.AreEqual(nearest, Draw(true));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EditorMaterialsKeepCutoutsAndAdditiveFacesSeparateFromAlphaBlending(bool skin)
    {
        using var device = CreateDevice();
        using var viewport = new WadViewportRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65);
        var renderer = viewport.Objects;
        var background = new Vector4(0.0f, 0.0f, 1.0f, 1.0f);

        static WadMesh Face(byte alpha, BlendMode mode)
        {
            var mesh = CreateRedVertexMesh();
            var image = ImageC.CreateNew(4, 4);

            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                    image.SetPixel(x, y, 255, 0, 0, alpha);
            }

            var polygon = mesh.Polys[0];
            polygon.Texture.Texture = new WadTexture(image);
            polygon.Texture.BlendMode = mode;
            mesh.Polys[0] = polygon;
            return mesh;
        }

        uint Center(WadMesh mesh)
        {
            var pixels = surface.Draw(background, commands =>
            {
                if (skin)
                {
                    renderer.RenderSkin(commands, mesh, Matrix4x4.Identity, [Matrix4x4.Identity]);
                    return;
                }

                renderer.BeginMeshBatch();
                renderer.QueueMesh(mesh, Matrix4x4.Identity);
                renderer.FlushMeshBatch(commands, Matrix4x4.Identity);
            });
            return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4) & 0xFFFFFF;
        }

        var normal = Face(64, BlendMode.Normal);
        var additive = Face(64, BlendMode.Additive);
        Assert.AreEqual(0xFF0000u, Center(normal));
        Assert.AreEqual(0x4000FFu, Center(additive));
        Assert.AreEqual(0x0000FFu, Center(Face(0, BlendMode.Normal)));
        Assert.AreEqual(0x0000FFu, Center(Face(2, BlendMode.Normal)));
        Assert.AreEqual(0xFF0000u, Center(Face(3, BlendMode.Normal)));
        renderer.BlendTransparentFaces = true;
        Assert.AreEqual(0x4000BFu, Center(normal));
        Assert.AreEqual(0x4000FFu, Center(additive));
        renderer.AlphaTest = false;
        Assert.AreEqual(0xFF0000u, Center(additive));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void ReusingASkinWithDifferentSkeletonsKeepsPickingAndRenderingAligned()
    {
        var mesh = CreateRedVertexMesh();

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexWeights.Add(new VertexWeight { Index = [1, 200, 0, 0], Weight = [0.25f, 0.75f, 0, 0] });

        var actor = new WadMoveable(new WadMoveableId(1));
        actor.Bones.Add(new WadBone { Mesh = mesh });
        var single = new AnimationPose(actor);
        single.AnimationTransforms[0] = Matrix4x4.CreateTranslation(1.0f, 0, 0);
        actor.Bones.Add(new WadBone { Mesh = mesh });
        var pair = new AnimationPose(actor);
        pair.AnimationTransforms[1] = Matrix4x4.CreateTranslation(-1.0f, 0, 0);

        using var device = CreateDevice();
        using var viewport = new WadViewportRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65, antialias: false);

        void Check(AnimationPose pose, int expectedBone, int x)
        {
            viewport.Begin();
            var pixels = surface.Draw(Vector4.Zero, commands => viewport.DrawSkin(commands, mesh, pose, Matrix4x4.Identity, true));
            Assert.AreEqual(255, (int)pixels[(32 * 65 + x) * 4 + 3]);
            Assert.AreEqual(0, (int)pixels[(32 * 65 + 32) * 4 + 3]);
            var ray = new Ray(new Vector3((x - 32) / 32.5f, 0, 0), Vector3.UnitZ);
            float nearest = float.PositiveInfinity;
            Assert.AreEqual(expectedBone, viewport.PickSkinBone(ray, ref nearest));
            Assert.AreEqual(0.5f, nearest, 0.0001f);
        }

        Check(single, 0, 56);
        Check(pair, 1, 8);
        Check(single, 0, 56);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void SkinPickingTracksTheRenderedPoseAndInterpolatesBoneWeightsAtTheHit()
    {
        var mesh = CreateRedVertexMesh();
        var broken = mesh.Polys[0];
        broken.Index1 = -1;
        mesh.Polys.Insert(0, broken);

        const int last = WadMoveablePose.MaxBones - 1;
        mesh.VertexWeights =
        [
            new VertexWeight { Index = [last, 0, 0, 0], Weight = [0.8f, 0.2f, 0, 0] },
            new VertexWeight { Index = [0, last, 0, 0], Weight = [1, 0, 0, 0] },
            new VertexWeight { Index = [last, 0, 0, 0], Weight = [0.5f, 0.5f, 0, 0] }
        ];
        var moveable = new WadMoveable(new WadMoveableId(1));

        for (int i = 0; i < last; i++)
            moveable.Bones.Add(new WadBone { Mesh = mesh });

        moveable.Bones.Add(new WadBone { Mesh = mesh, Translation = Vector3.UnitX });
        var pose = new AnimationPose(moveable);
        pose.AnimationTransforms[last] = pose.BindPoseTransforms[last];

        using var device = CreateDevice();
        using var viewport = new WadViewportRenderer(device);
        using var surface = new OffscreenSurface(device, 65, 65);

        byte[] Draw(bool animated = true)
        {
            viewport.Begin();
            return surface.Draw(Vector4.Zero, commands => viewport.DrawSkin(commands, mesh, pose, Matrix4x4.Identity, animated));
        }

        var left = new Ray(new Vector3(-0.5f, -0.5f, 0), Vector3.UnitZ);
        var right = new Ray(new Vector3(0.5f, -0.5f, 0), Vector3.UnitZ);
        var bindPixels = Draw();
        Assert.IsTrue(bindPixels[(48 * 65 + 16) * 4 + 3] > 0);
        float nearest = 0.25f;
        Assert.AreEqual(-1, viewport.PickSkinBone(left, ref nearest));
        nearest = float.PositiveInfinity;
        Assert.AreEqual(last, viewport.PickSkinBone(left, ref nearest));
        Assert.AreEqual(0.5f, nearest, 0.0001f);
        nearest = float.PositiveInfinity;
        Assert.AreEqual(0, viewport.PickSkinBone(right, ref nearest));

        pose.AnimationTransforms[last] = pose.BindPoseTransforms[last] * Matrix4x4.CreateTranslation(0.8f, 0.0f, 0.0f);
        nearest = float.PositiveInfinity;
        Assert.AreEqual(last, viewport.PickSkinBone(left, ref nearest));
        var animatedPixels = Draw();
        Assert.AreEqual(0, (int)animatedPixels[(48 * 65 + 16) * 4 + 3]);
        nearest = float.PositiveInfinity;
        Assert.AreEqual(-1, viewport.PickSkinBone(left, ref nearest));

        CollectionAssert.AreEqual(bindPixels, Draw(animated: false));
        nearest = float.PositiveInfinity;
        Assert.AreEqual(last, viewport.PickSkinBone(left, ref nearest));
        CollectionAssert.AreEqual(animatedPixels, Draw());

        viewport.Begin();
        Assert.AreEqual(-1, viewport.PickSkinBone(right, ref nearest));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void EnlargedSpriteMapsTheViewportToTexelCenters()
    {
        using var device = CreateDevice();
        using var renderer = new WadObjectPreviewRenderer(device);
        using var surface = new OffscreenSurface(device, 81, 65);
        var image = ImageC.CreateNew(4, 4);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                image.SetPixel(x, y, (byte)(x * 60), (byte)(y * 60), 0);
        }

        var sprite = new WadTexture(image);
        var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderSprite(commands, sprite, 81, 65));
        uint Pixel(int x, int y) => BitConverter.ToUInt32(pixels, (y * 81 + x) * 4);

        Assert.AreEqual(0u, Pixel(10, 4));
        Assert.AreEqual(0xFF000000u, Pixel(12, 4));
        Assert.AreEqual(0xFF3C3C00u, Pixel(24, 16));
        Assert.AreEqual(0xFF787800u, Pixel(56, 48));
        Assert.AreEqual(0xFFB4B400u, Pixel(68, 60));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void WideSpriteRetainsItsAspectAndSamplesBothEndsOfTheOriginal()
    {
        var image = ImageC.CreateNew(4096, 256);
        var source = MemoryMarshal.Cast<byte, uint>(image.ToByteArray().AsSpan());

        for (int y = 0; y < image.Height; y++)
        {
            var row = source.Slice(y * image.Width, image.Width);
            row[..2048].Fill(0xFFFF0000u);
            row[2048..].Fill(0xFF00FF00u);
        }

        var sprite = new WadTexture(image);
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 257, 65);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderSprite(commands, sprite, 257, 65));
            uint Pixel(int x, int y) => BitConverter.ToUInt32(pixels, (y * 257 + x) * 4);

            Assert.AreEqual(0xFFFF0000u, Pixel(24, 32));
            Assert.AreEqual(0xFF00FF00u, Pixel(232, 32));
            Assert.AreEqual(0u, Pixel(128, 20));
            Assert.AreEqual(4096, sprite.Image.Width);
            Assert.AreEqual(256, sprite.Image.Height);
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void FullViewportAtlasRebuildsAllQueuedMeshesTogether(bool includeSkin)
    {
        using var device = CreateDevice();
        using var viewport = new WadViewportRenderer(device);
        using var surface = new OffscreenSurface(device, 100, 40, antialias: false);
        var meshes = new List<WadMesh>();
        uint[] colors = [0xFFFF0000, 0xFF00FF00, 0xFF0000FF, 0xFFFFFF00, 0xFF00FFFF];

        for (int i = 0; i < colors.Length; i++)
        {
            var mesh = CreateRedVertexMesh();
            var image = ImageC.CreateNew(1100, 1100);
            MemoryMarshal.Cast<byte, uint>(image.ToByteArray().AsSpan()).Fill(colors[i]);
            var face = mesh.Polys[0];
            face.Texture.Texture = new WadTexture(image);
            mesh.Polys[0] = face;
            mesh.VertexColors.Clear();

            for (int j = 0; j < mesh.VertexPositions.Count; j++)
            {
                var point = mesh.VertexPositions[j];
                point.X = point.X * 0.19f + i * 0.4f - 0.8f;
                mesh.VertexPositions[j] = point;
            }

            meshes.Add(mesh);
        }

        // Fill the atlas with the first four meshes before switching to the larger batch.
        surface.Draw(Vector4.Zero, commands =>
        {
            viewport.Begin();

            for (int i = 0; i < meshes.Count - 1; i++)
                viewport.Objects.QueueMesh(meshes[i], Matrix4x4.Identity);

            viewport.Objects.FlushMeshBatch(commands, Matrix4x4.Identity);
        });

        for (int frame = 0; frame < 2; frame++)
        {
            var pixels = surface.Draw(Vector4.Zero, commands =>
            {
                viewport.Begin();

                for (int i = 0; i < meshes.Count - 1; i++)
                    viewport.Objects.QueueMesh(meshes[i], Matrix4x4.Identity);

                if (includeSkin)
                {
                    viewport.Objects.RenderSkin(commands, meshes[^1], Matrix4x4.Identity, [Matrix4x4.Identity]);
                }
                else
                {
                    viewport.Objects.QueueMesh(meshes[^1], Matrix4x4.Identity);
                    viewport.Objects.FlushMeshBatch(commands, Matrix4x4.Identity);
                }
            });

            for (int i = 0; i < colors.Length; i++)
                Assert.AreEqual(colors[i], BitConverter.ToUInt32(pixels, (20 * 100 + 10 + i * 20) * 4));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void ExpandingTheAtlasPreservesCachedSpritesAcrossLayers()
    {
        static WadTexture Sprite(uint color)
        {
            // Each square takes more than half the layer along both axes.
            var image = ImageC.CreateNew(1100, 1100);
            MemoryMarshal.Cast<byte, uint>(image.ToByteArray().AsSpan()).Fill(color);
            return new WadTexture(image);
        }

        var device = CreateDevice();

        using (device)
        {
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 65, 65);
            var red = Sprite(0xFFFF0000);
            var green = Sprite(0xFF00FF00);
            var blue = Sprite(0xFF0000FF);

            uint Center(WadTexture sprite)
            {
                var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderSprite(commands, sprite, 65, 65));
                return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4);
            }

            Assert.AreEqual(0xFFFF0000u, Center(red));
            Assert.AreEqual(0xFF00FF00u, Center(green));
            Assert.AreEqual(0xFF0000FFu, Center(blue));
            Assert.AreEqual(0xFFFF0000u, Center(red));
            Assert.AreEqual(0xFF00FF00u, Center(green));
            renderer.InvalidateAll();
            Assert.AreEqual(0xFF0000FFu, Center(blue));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void EngineMoveablesProduceVisiblePixelsWithoutAWindow()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Wads", "TombEngine.wad2");
        var wad = Wad2Loader.LoadFromFile(path, withSounds: false);
        Assert.IsTrue(wad.Moveables.Count > 0);
        var device = CreateDevice();

        using (device)
        {
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 128, 128);
            var pixels = new byte[128 * 128 * 4];

            foreach (var item in wad.Moveables.Values)
            {
                var camera = renderer.CreateCamera(item, 50.0f);
                Assert.IsNotNull(camera, $"Missing bounds for moveable {item.Id.TypeId}.");
                var projection = camera.GetViewProjectionMatrix(128, 128);
                surface.Draw(Vector4.Zero, commands => renderer.Render(commands, item, projection), pixels);
                Assert.IsTrue(pixels.AsSpan().ContainsAnyExcept((byte)0), $"Empty preview for moveable {item.Id.TypeId}.");
            }
        }

        AssertNoValidationErrors(device);
    }
}
