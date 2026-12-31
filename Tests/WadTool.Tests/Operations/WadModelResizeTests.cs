#nullable enable

using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Operations;

/// <summary>The resize of moveables and statics by a factor along each axis.</summary>
[TestClass]
public sealed class WadModelResizeTests
{
    private const float QuarterTurn = 90.0f;

    [TestMethod]
    public void AStaticGetsExactlyItsFactors_AndTheOldOneStaysAsItWas()
    {
        var wad = WadFixture.Create();
        var before = wad.Statics[new WadStaticId(5)];
        string dump = WadTextDump.Dump(wad);
        var factors = new Vector3(2, 0.5f, 3);

        var after = (WadStatic)WadModelResize.Resize(wad, before, factors, true)!;

        Assert.AreEqual(dump, WadTextDump.Dump(wad), "The wad gets the copy only when it is put there.");
        CollectionAssert.AreEqual(before.Mesh.VertexPositions.ConvertAll(position => position * factors), after.Mesh.VertexPositions);
        Assert.AreEqual(new BoundingBox(new Vector3(-1024, -512, -1536), new Vector3(1024, 0, 1536)), after.VisibilityBox);
        Assert.AreEqual(new BoundingBox(new Vector3(-512, -384, -768), new Vector3(512, 0, 768)), after.CollisionBox);
        Assert.AreEqual(new Vector3(256, -128, 192), after.Lights[1].Position);
        Assert.AreEqual(1.5f * MathF.Cbrt(3.0f), after.Lights[1].Radius, 0.0001f, "The range of a light gets the mean factor.");
        Assert.AreEqual(before.Lights[1].Intensity, after.Lights[1].Intensity);
        Assert.AreEqual(after.Mesh.CalculateBoundingBox(), after.Mesh.BoundingBox);
        CollectionAssert.AreEqual(before.Mesh.VertexColors, after.Mesh.VertexColors);
        Assert.IsTrue(after.Mesh.VertexNormals.TrueForAll(static normal => MathF.Abs(normal.Length() - 1.0f) < 0.0001f || normal == Vector3.Zero));
        Assert.AreEqual(before.Shatter, after.Shatter);
        Assert.IsTrue(after.LuaProperties.Contains("Solid"));
    }

    [TestMethod]
    public void TheJointsStayTogetherInEveryPose_AlsoOfTurnedParts()
    {
        var wad = new Wad2();
        var before = CreateTurnedModel();
        var after = (WadMoveable)WadModelResize.Resize(wad, before, new Vector3(2, 0.5f, 3), true)!;

        for (int frame = 0; frame < before.Animations[0].KeyFrames.Count; frame++)
        {
            var transforms = GetTransforms(after, after.Animations[0].KeyFrames[frame]);

            for (int bone = 1; bone < after.Bones.Count; bone++)
            {
                // The first vertex of each part is where it hangs on the part before, whose last vertex is there too.
                var hanger = Vector3.Transform(after.Bones[bone - 1].Mesh.VertexPositions[^1], transforms[bone - 1]);
                var hanging = Vector3.Transform(after.Bones[bone].Mesh.VertexPositions[0], transforms[bone]);

                Assert.AreEqual(0.0f, Vector3.Distance(hanger, hanging), 0.01f, "Bone " + bone + " in key frame " + frame);
            }
        }

        // The upright root stands on the floor as before: its lowest point is at the height 0.
        Assert.AreEqual(0.0f, GetLowest(before, 0), 0.01f);
        Assert.AreEqual(0.0f, GetLowest(after, 0), 0.01f);
    }

    [TestMethod]
    public void ACalculatedCollisionBoxFitsTheTurnedPartsAgain_AndASetOneGetsTheFactors()
    {
        var wad = new Wad2();
        var before = CreateTurnedModel();
        var keyFrames = before.Animations[0].KeyFrames;
        var boxes = WadAnimationPoses.CalculateBoxes(wad, before, keyFrames, null);

        for (int i = 0; i < keyFrames.Count; i++)
            keyFrames[i].BoundingBox = boxes[i];

        keyFrames[2].BoundingBox = new BoundingBox(new Vector3(-10, 700, -30), new Vector3(10, 0, 30));

        var factors = new Vector3(2, 0.5f, 3);
        var after = (WadMoveable)WadModelResize.Resize(wad, before, factors, true)!;
        var expected = WadAnimationPoses.CalculateBoxes(wad, after, after.Animations[0].KeyFrames, null);

        Assert.AreEqual(expected[0], after.Animations[0].KeyFrames[0].BoundingBox);
        Assert.AreEqual(expected[1], after.Animations[0].KeyFrames[1].BoundingBox);
        Assert.AreNotEqual(boxes[1].Maximum * factors, expected[1].Maximum, "A turned part makes another box than the factors alone.");
        Assert.AreEqual(new BoundingBox(new Vector3(-20, 350, -90), new Vector3(20, 0, 90)), after.Animations[0].KeyFrames[2].BoundingBox);
    }

    [TestMethod]
    public void TheMovementFollowsTheFactorOfItsDirection_OrStays()
    {
        var wad = WadFixture.Create();
        var before = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];
        var walk = before.Animations[1];
        (walk.StartVelocity, walk.EndVelocity, walk.StartLateralVelocity, walk.EndLateralVelocity) = (10, 20, 30, 40);
        var factors = new Vector3(2, 3, 4);

        var after = ((WadMoveable)WadModelResize.Resize(wad, before, factors, true)!).Animations;
        var still = ((WadMoveable)WadModelResize.Resize(wad, before, factors, false)!).Animations;

        Assert.AreEqual((40.0f, 80.0f, 60.0f, 80.0f), (after[1].StartVelocity, after[1].EndVelocity, after[1].StartLateralVelocity, after[1].EndLateralVelocity));
        Assert.AreEqual((20, -60, 120), (after[1].AnimCommands[0].Parameter1, after[1].AnimCommands[0].Parameter2, after[1].AnimCommands[0].Parameter3), "The position goes along X, Y and Z.");
        Assert.AreEqual((160, 150), (after[2].AnimCommands[0].Parameter1, after[2].AnimCommands[0].Parameter2), "A jump goes forward and up.");
        Assert.AreEqual(walk.AnimCommands[1].Parameter2, after[1].AnimCommands[1].Parameter2, "A sound stays the same.");
        Assert.AreEqual(walk.KeyFrames[3].Offset * factors, after[1].KeyFrames[3].Offset);

        Assert.AreEqual((10.0f, 40.0f), (still[1].StartVelocity, still[1].EndLateralVelocity));
        Assert.AreEqual((10, -20, 30), (still[1].AnimCommands[0].Parameter1, still[1].AnimCommands[0].Parameter2, still[1].AnimCommands[0].Parameter3));
        Assert.AreEqual(walk.KeyFrames[3].Offset * factors, still[1].KeyFrames[3].Offset, "The pose follows the size in any case.");
        Assert.AreEqual(10, walk.StartVelocity);
    }

    [TestMethod]
    public void ThereAndBackGivesTheModelAgain()
    {
        var wad = WadFixture.Create();

        foreach (var (there, back) in new[] { (new Vector3(2), new Vector3(0.5f)), (new Vector3(2, 0.25f, 3), new Vector3(0.5f, 4, 1 / 3.0f)) })
        {
            var before = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];
            var after = (WadMoveable)WadModelResize.Resize(wad, WadModelResize.Resize(wad, before, there, true)!, back, true)!;

            for (int i = 0; i < before.Bones.Count; i++)
            {
                AssertNear(before.Bones[i].Translation, after.Bones[i].Translation);
                AssertNear(before.Bones[i].Mesh, after.Bones[i].Mesh);
            }

            AssertNear(before.Skin!, after.Skin!);

            for (int i = 0; i < before.Animations.Count; i++)
            {
                Assert.AreEqual(before.Animations[i].StartVelocity, after.Animations[i].StartVelocity, 0.01f);

                for (int frame = 0; frame < before.Animations[i].KeyFrames.Count; frame++)
                {
                    var (first, second) = (before.Animations[i].KeyFrames[frame], after.Animations[i].KeyFrames[frame]);

                    AssertNear(first.Offset, second.Offset);
                    AssertNear(first.BoundingBox.Minimum, second.BoundingBox.Minimum);
                    AssertNear(first.BoundingBox.Maximum, second.BoundingBox.Maximum);
                    CollectionAssert.AreEqual(first.Angles, second.Angles);
                }
            }
        }
    }

    [TestMethod]
    public void WhatTheFilesOfTheGamesCannotHoldIsRefusedWithTheLargestFactor()
    {
        var wad = WadFixture.Create();
        var wadStatic = wad.Statics[new WadStaticId(5)];

        // The visibility box is 1024 high.
        wadStatic.Mesh.VertexPositions = [new Vector3(100), Vector3.Zero];
        wadStatic.Mesh.VertexNormals = [Vector3.UnitY, Vector3.UnitY];
        var error = Assert.ThrowsException<ArgumentException>(() => WadModelResize.Resize(wad, wadStatic, new Vector3(1, 32, 1), true));

        StringAssert.Contains(error.Message, "The factor 32 along Y is too large: the visibility box would reach 32768, and the files of the games hold up to 32767. The largest factor that fits is 31.99.");
        Assert.IsNotNull(WadModelResize.Resize(wad, wadStatic, new Vector3(1, 31.99f, 1), true));

        foreach (float factor in new[] { 0.0f, -1.0f, float.NaN, float.PositiveInfinity })
            Assert.ThrowsException<ArgumentException>(() => WadModelResize.Resize(wad, wadStatic, new Vector3(1, 1, factor), true));

        Assert.IsNull(WadModelResize.Resize(wad, wadStatic, Vector3.One, true), "Factor 1 changes nothing.");
    }

    [TestMethod]
    public void TurnedPartsAreToldOnlyWithDifferentFactors()
    {
        var wad = new Wad2();
        var model = CreateTurnedModel();

        Assert.AreEqual(0, WadModelResize.Describe(wad, model, new Vector3(2)).Count);
        Assert.AreEqual(1, WadModelResize.Describe(wad, model, new Vector3(2, 1, 1)).Count);

        model.Animations.Clear();
        Assert.AreEqual(0, WadModelResize.Describe(wad, model, new Vector3(2, 1, 1)).Count);
        Assert.AreEqual(new Vector3(40, 300, 40), WadModelResize.GetSize(wad, model, new Vector3(2, 1, 2)));
    }

    // Three parts in a chain, each 100 high; the parts turn by quarters in the later key frames.
    private static WadMoveable CreateTurnedModel()
    {
        var model = new WadMoveable(new WadMoveableId(500));
        var animation = new WadAnimation();

        for (int i = 0; i < 3; i++)
        {
            var mesh = new WadMesh { Name = "Part" + i, VertexPositions = [Vector3.Zero, new(-10, 0, -10), new(10, 100, 10), new(0, 100, 0)] };
            model.Bones.Add(new WadBone { Name = "Bone" + i, Mesh = mesh, Translation = i == 0 ? Vector3.Zero : new Vector3(0, 100, 0) });
        }

        foreach (var turns in new Vector3[][] { [Vector3.Zero, Vector3.Zero, Vector3.Zero], [Vector3.Zero, new(QuarterTurn, 0, 0), new(0, 0, QuarterTurn)], [new(0, QuarterTurn, 0), new(0, 0, QuarterTurn), new(30, 40, 50)] })
        {
            var keyFrame = new WadKeyFrame();
            keyFrame.Angles.AddRange(turns.Select(static turn => new WadKeyFrameRotation { Rotations = turn }));
            animation.KeyFrames.Add(keyFrame);
        }

        model.Animations.Add(animation);

        return model;
    }

    private static List<Matrix4x4> GetTransforms(WadMoveable model, WadKeyFrame keyFrame)
    {
        List<Matrix4x4> transforms = [];

        for (int i = 0; i < model.Bones.Count; i++)
        {
            var turn = keyFrame.Angles[i].RotationVectorInRadians;
            var transform = Matrix4x4.CreateFromYawPitchRoll(turn.Y, turn.X, turn.Z) * Matrix4x4.CreateTranslation(i == 0 ? keyFrame.Offset : model.Bones[i].Translation);

            // Every part hangs on the one before it.
            transforms.Add(i == 0 ? transform : transform * transforms[i - 1]);
        }

        return transforms;
    }

    private static float GetLowest(WadMoveable model, int frame)
    {
        var transforms = GetTransforms(model, model.Animations[0].KeyFrames[frame]);

        return model.Bones.SelectMany((bone, index) => bone.Mesh.VertexPositions.Select(position => Vector3.Transform(position, transforms[index]).Y)).Min();
    }

    private static void AssertNear(WadMesh expected, WadMesh actual)
    {
        for (int i = 0; i < expected.VertexPositions.Count; i++)
            AssertNear(expected.VertexPositions[i], actual.VertexPositions[i]);

        for (int i = 0; i < expected.VertexNormals.Count; i++)
            AssertNear(expected.VertexNormals[i], actual.VertexNormals[i]);

        AssertNear(expected.BoundingSphere.Center, actual.BoundingSphere.Center);
        Assert.AreEqual(expected.BoundingSphere.Radius, actual.BoundingSphere.Radius, 0.01f);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.AreEqual(0.0f, Vector3.Distance(expected, actual), 0.01f, expected + " is not " + actual);
}
