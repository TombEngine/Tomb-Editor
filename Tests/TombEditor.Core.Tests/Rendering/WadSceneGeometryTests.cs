using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering.Preview;
using TombLib.Wad;

namespace TombEditor.Tests.Rendering;

[TestClass]
public sealed class WadSceneGeometryTests
{
    [TestMethod]
    public void ScaledQuadsRespectTheNearestWorldHitOnBothTriangles()
    {
        var geometry = new WadSceneGeometry();
        var mesh = CreateQuad();
        var transform = Matrix4x4.CreateScale(2.0f, 3.0f, 4.0f) * Matrix4x4.CreateTranslation(10.0f, 20.0f, 30.0f);

        // Raise the last corner of the second triangle above the shared edge.
        mesh.VertexPositions[2] = Vector3.One;

        foreach (var point in new[] { new Vector3(0.25f, 0.25f, 0.0f), new Vector3(0.75f, 0.75f, 0.5f) })
        {
            var origin = Vector3.Transform(point, transform) - Vector3.UnitZ * 8.0f;
            var ray = new Ray(origin, Vector3.UnitZ);
            float nearest = 10.0f;

            Assert.IsTrue(geometry.Picker.TryPick(mesh, transform, ray, ref nearest));
            Assert.AreEqual(8.0f, nearest, 0.0001f);

            var farther = transform * Matrix4x4.CreateTranslation(Vector3.UnitZ);
            Assert.IsFalse(geometry.Picker.TryPick(mesh, farther, ray, ref nearest));
            Assert.IsFalse(geometry.Picker.TryPick(mesh, Matrix4x4.CreateScale(0.0f), ray, ref nearest));
            Assert.AreEqual(8.0f, nearest, 0.0001f);
        }
    }

    [TestMethod]
    public void PickingAcrossBonesKeepsTheClosestHitInWorldUnits()
    {
        var geometry = new WadSceneGeometry();
        var settings = new LevelSettings();
        var moveable = new WadMoveable(new WadMoveableId(1));
        moveable.Bones.Add(new WadBone { Mesh = CreateQuad() });
        moveable.Bones.Add(new WadBone { Mesh = CreateQuad(), Translation = -Vector3.UnitZ * 5.0f });

        var transform = Matrix4x4.CreateScale(2.0f, 3.0f, 4.0f) * Matrix4x4.CreateRotationY(0.7f) *
            Matrix4x4.CreateTranslation(10.0f, 20.0f, 30.0f);
        var direction = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, transform));
        var origin = Vector3.Transform(new Vector3(0.25f, 0.25f, -7.0f), transform);
        var ray = new Ray(origin, direction);
        float nearest = float.PositiveInfinity;

        Assert.IsTrue(geometry.TryPick(moveable, settings, transform, ray, ref nearest));
        Assert.AreEqual(8.0f, nearest, 0.0001f);

        nearest = 7.0f;
        Assert.IsFalse(geometry.TryPick(moveable, settings, transform, ray, ref nearest));
        Assert.AreEqual(7.0f, nearest);
    }

    [TestMethod]
    public void ReloadingTheWadUpdatesBoneOffsetsAndMeshBoundsTogether()
    {
        var geometry = new WadSceneGeometry();
        var settings = new LevelSettings();
        var moveable = new WadMoveable(new WadMoveableId(1));
        var mesh = CreateQuad();
        moveable.Bones.Add(new WadBone { Mesh = new WadMesh() });
        moveable.Bones.Add(new WadBone { Mesh = mesh, Translation = Vector3.UnitZ });

        var ray = new Ray(new Vector3(0.5f, 0.5f, 0.0f), Vector3.UnitZ);
        float nearest = float.PositiveInfinity;

        Assert.IsTrue(geometry.TryPick(moveable, settings, Matrix4x4.Identity, ray, ref nearest));
        Assert.AreEqual(1.0f, nearest, 0.0001f);

        moveable.Bones[1].Translation = new Vector3(-2.0f, 0.0f, 4.0f);

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexPositions[i] += Vector3.UnitX * 2.0f;

        geometry.Clear();
        nearest = float.PositiveInfinity;

        Assert.IsTrue(geometry.TryPick(moveable, settings, Matrix4x4.Identity, ray, ref nearest));
        Assert.AreEqual(4.0f, nearest, 0.0001f);
    }

    [TestMethod]
    public void WeightedSkinUsesBindRelativeRotationsAndSharesThePosedMeshWithPicking()
    {
        var geometry = new WadSceneGeometry();
        var settings = new LevelSettings { GameVersion = TRVersion.Game.TombEngine };
        var skin = CreateQuad();
        var moveable = new WadMoveable(new WadMoveableId(1)) { Skin = skin };
        var hidden = new WadMesh { Hidden = true };
        moveable.Bones.Add(new WadBone { Mesh = hidden });
        moveable.Bones.Add(new WadBone { Mesh = hidden, Translation = Vector3.UnitX });
        var animation = new WadAnimation();
        var frame = new WadKeyFrame { Offset = Vector3.UnitZ * 5.0f };
        frame.Angles.Add(default);
        frame.Angles.Add(new WadKeyFrameRotation { Rotations = new Vector3(0, 0, 90) });
        animation.KeyFrames.Add(frame);
        moveable.Animations.Add(animation);

        for (int i = 0; i < skin.VertexPositions.Count; i++)
        {
            // Missing bones and invalid weights must not dilute the two valid influences.
            skin.VertexWeights.Add(new VertexWeight { Index = [0, 1, 2, 0], Weight = [2, 2, 1, float.NaN] });
            skin.VertexNormals.Add(Vector3.UnitX);
        }

        var pose = geometry.GetPose(moveable, settings);
        Assert.AreEqual(1, pose.Length);
        var part = pose[0];
        Assert.AreSame(part.Mesh, geometry.GetPose(moveable, settings)[0].Mesh);
        Assert.AreEqual(Vector3.Zero, skin.VertexPositions[0]);
        Assert.AreEqual(Vector3.UnitX, skin.VertexNormals[0]);
        Assert.AreEqual(part.Mesh.CalculateBoundingBox(), part.Mesh.BoundingBox);
        var expectedNormal = Vector3.Normalize(Vector3.UnitX + Vector3.UnitY);
        Assert.IsTrue(Vector3.Distance(expectedNormal, part.Mesh.VertexNormals[0]) < 0.0001f);
        Assert.IsTrue(Vector3.Distance(part.Mesh.VertexPositions[0], new Vector3(0.5f, -0.5f, 5.0f)) < 0.0001f);
        float nearest = float.PositiveInfinity;
        var ray = new Ray(new Vector3(0.5f, -0.25f, 0.0f), Vector3.UnitZ);
        Assert.IsTrue(geometry.TryPick(moveable, settings, Matrix4x4.Identity, ray, ref nearest));
        Assert.AreEqual(5.0f, nearest, 0.0001f);

        animation.KeyFrames.Clear();
        geometry.Clear();
        var bindPose = geometry.GetPose(moveable, settings)[0];
        Assert.AreEqual(Vector3.Zero, bindPose.Mesh.VertexPositions[0]);
        Assert.AreEqual(Vector3.UnitX, bindPose.Mesh.VertexNormals[0]);
        nearest = float.PositiveInfinity;
        ray = new Ray(new Vector3(0.25f, 0.75f, -1.0f), Vector3.UnitZ);
        Assert.IsTrue(geometry.Picker.TryPick(bindPose.Mesh, bindPose.Transform, ray, ref nearest));
        Assert.AreEqual(1.0f, nearest, 0.0001f);

        settings.GameVersion = TRVersion.Game.TR4;
        geometry.Clear();
        Assert.AreEqual(2, geometry.GetPose(moveable, settings).Length);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RigidBonesRemainPickableUntilTheSkinHasAUsableFace(bool brokenQuad)
    {
        var geometry = new WadSceneGeometry();
        var settings = new LevelSettings { GameVersion = TRVersion.Game.TombEngine };
        var skin = CreateQuad();

        if (brokenQuad)
        {
            var face = skin.Polys[0];
            face.Index3 = skin.VertexPositions.Count;
            skin.Polys[0] = face;
        }
        else
            skin.Polys.Clear();

        var moveable = new WadMoveable(new WadMoveableId(1)) { Skin = skin };
        var mesh = CreateQuad();
        mesh.Hidden = true;
        moveable.Bones.Add(new WadBone { Mesh = mesh });
        var pose = geometry.GetPose(moveable, settings);
        Assert.AreEqual(1, pose.Length);
        Assert.AreSame(mesh, pose[0].Mesh);

        float nearest = float.PositiveInfinity;
        var ray = new Ray(new Vector3(0.25f, 0.75f, -1.0f), Vector3.UnitZ);
        Assert.IsTrue(geometry.Picker.TryPick(pose[0].Mesh, pose[0].Transform, ray, ref nearest));

        skin.Polys.Add(mesh.Polys[0]);
        geometry.Clear();
        pose = geometry.GetPose(moveable, settings);
        Assert.AreEqual(1, pose.Length);
        Assert.AreSame(skin, pose[0].Mesh);
        nearest = float.PositiveInfinity;
        Assert.IsTrue(geometry.Picker.TryPick(pose[0].Mesh, pose[0].Transform, ray, ref nearest));
    }

    [TestMethod]
    public void SkinQuadReplacesRigidPickingOnlyWhenAtLeastOneTriangleHasDistinctCorners()
    {
        var geometry = new WadSceneGeometry();
        var settings = new LevelSettings { GameVersion = TRVersion.Game.TombEngine };
        var skin = CreateQuad();
        var rigid = CreateQuad();
        rigid.Hidden = true;
        var moveable = new WadMoveable(new WadMoveableId(1)) { Skin = skin };
        moveable.Bones.Add(new WadBone { Mesh = rigid });

        // Both triangles share the diagonal between corners 1 and 3.
        var face = skin.Polys[0];
        face.Index3 = face.Index1;
        skin.Polys[0] = face;
        var pose = geometry.GetPose(moveable, settings);
        Assert.AreEqual(1, pose.Length);
        Assert.AreSame(rigid, pose[0].Mesh);

        face.Index3 = 3;
        face.Index0 = face.Index1;
        skin.Polys[0] = face;
        geometry.Clear();
        pose = geometry.GetPose(moveable, settings);
        Assert.AreEqual(1, pose.Length);
        var part = pose[0];
        Assert.AreSame(skin, part.Mesh);

        float nearest = float.PositiveInfinity;
        var ray = new Ray(new Vector3(0.75f, 0.75f, -1.0f), Vector3.UnitZ);
        Assert.IsTrue(geometry.Picker.TryPick(part.Mesh, part.Transform, ray, ref nearest));
    }

    [TestMethod]
    public void SeparateSkinModelSuppliesGeometryWhileLaraSuppliesThePose()
    {
        var skeleton = new WadMoveable(WadMoveableId.Lara);
        skeleton.Bones.Add(new WadBone());
        skeleton.Bones.Add(new WadBone { Translation = Vector3.UnitX });
        var animation = new WadAnimation();
        animation.KeyFrames.Add(new WadKeyFrame { Offset = Vector3.UnitZ });
        skeleton.Animations.Add(animation);

        var model = new WadMoveable(new WadMoveableId(8));
        model.Bones.Add(new WadBone { Mesh = CreateQuad() });
        var hand = CreateQuad();
        model.Bones.Add(new WadBone { Mesh = hand, Translation = Vector3.UnitY });

        var pose = WadMoveablePose.BuildDefaultPose(skeleton, model, showSkin: false);
        Assert.AreSame(hand, pose[1].Mesh);
        Assert.AreEqual(Vector3.UnitX + Vector3.UnitZ, pose[1].Transform.Translation);
    }

    private static WadMesh CreateQuad() => new()
    {
        VertexPositions = [Vector3.Zero, Vector3.UnitX, Vector3.One - Vector3.UnitZ, Vector3.UnitY],
        Polys = [new WadPolygon { Shape = WadPolygonShape.Quad, Index0 = 0, Index1 = 1, Index2 = 2, Index3 = 3 }]
    };
}
