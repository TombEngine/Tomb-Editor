using System.Numerics;
using TombEditor.Navigation;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Tests.Navigation;

/// <summary>
/// The camera of a look: the editor's orbit camera given by heading, pitch and distance, made from two points or from the focus of a room, an area or an object.
/// </summary>
[TestClass]
public sealed class LookCameraTests
{
    [TestMethod]
    [DataRow(0.0f, 0.0f)]
    [DataRow(90.0f, 30.0f)]
    [DataRow(225.0f, -45.0f)]
    [DataRow(310.0f, 89.0f)]
    public void ACameraMadeFromTwoPointsStandsAtThePosition_AndTheRendererCameraStandsThereToo(float heading, float pitch)
    {
        var target = new Vector3(4096.0f, -512.0f, 9216.0f);
        LookCamera orbit = LookCamera.Create(target, heading, pitch, 3000.0f, 50.0f);

        LookCamera fromPoints = LookCamera.FromPoints(orbit.Position, target, 50.0f);

        Assert.AreEqual(heading, fromPoints.HeadingDegrees, 0.01f);
        Assert.AreEqual(pitch, fromPoints.PitchDegrees, 0.01f);
        Assert.AreEqual(3000.0f, fromPoints.Distance, 0.5f);
        AssertNear(orbit.Position, fromPoints.ToCamera().GetPosition());
    }

    [TestMethod]
    public void TheHeadingIsTheDirectionTheCameraLooksToward_AndThePitchHowFarItLooksDown()
    {
        var target = new Vector3(2048.0f, 0.0f, 2048.0f);

        LookCamera towardPlusX = LookCamera.FromPoints(target - new Vector3(1024.0f, 0.0f, 0.0f), target, 50.0f);
        LookCamera towardMinusZ = LookCamera.FromPoints(target + new Vector3(0.0f, 0.0f, 1024.0f), target, 50.0f);
        LookCamera fromAbove = LookCamera.FromPoints(target + new Vector3(0.0f, 4096.0f, 0.0f), target, 50.0f);

        Assert.AreEqual(90.0f, towardPlusX.HeadingDegrees, 0.01f);
        Assert.AreEqual(0.0f, towardPlusX.PitchDegrees, 0.01f);
        Assert.AreEqual(180.0f, towardMinusZ.HeadingDegrees, 0.01f);
        Assert.AreEqual(90.0f, fromAbove.PitchDegrees, 0.01f);
        Assert.AreEqual(LookCamera.DefaultHeadingDegrees, fromAbove.HeadingDegrees, "Straight down, the points give no heading, so the camera keeps the default one.");
        AssertNear(target + new Vector3(0.0f, 4096.0f, 0.0f), fromAbove.ToCamera().GetPosition());
    }

    [TestMethod]
    public void TheTargetIsInTheMiddleOfThePicture_WhateverItsSize()
    {
        var target = new Vector3(-3000.0f, 700.0f, 12000.0f);
        LookCamera camera = LookCamera.Create(target, 133.0f, 21.0f, 5000.0f, 70.0f);

        foreach ((int width, int height) in new[] { (768, 512), (128, 1024) })
        {
            Vector4 clip = Vector4.Transform(new Vector4(target, 1.0f), camera.GetViewProjection(width, height));

            Assert.AreEqual(0.0f, clip.X / clip.W, 1e-4f);
            Assert.AreEqual(0.0f, clip.Y / clip.W, 1e-4f);
            Assert.IsTrue(clip.Z / clip.W is > 0.0f and < 1.0f, "The target is between the near and the far plane.");
        }
    }

    [TestMethod]
    public void AnOrbitOfTheFocusOfARoomWithTheDefaultAnglesIsTheResetCameraOfTheEditor()
    {
        var level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0] ?? throw new InvalidOperationException("The level has a room.");
        ViewFocus focus = ViewFocus.OfRoom(room);

        LookCamera look = LookCamera.Orbit(focus, LookCamera.DefaultHeadingDegrees, LookCamera.DefaultPitchDegrees, 50.0f);

        // The reset of the 3D view: rotation 0.6 around X, a half turn around Y, the field of view of the options in radians.
        var reset = new ArcBallCamera(focus.Target, 0.6f, MathF.PI, -MathF.PI / 2, MathF.PI / 2, focus.Distance, 100, 1000000, 50.0f * (MathF.PI / 180.0f));

        AssertNear(reset.GetPosition(), look.Position);
        Matrix4x4 expected = reset.GetViewProjectionMatrix(768, 512);
        Matrix4x4 actual = look.GetViewProjection(768, 512);

        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
                Assert.AreEqual(expected[row, column], actual[row, column], 1e-4f * MathF.Max(1.0f, MathF.Abs(expected[row, column])), $"Element {row}, {column}.");
        }
    }

    [TestMethod]
    public void ACameraOutOfRangeIsRefused()
    {
        var target = new Vector3(0.0f, 0.0f, 0.0f);

        _ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => LookCamera.FromPoints(target, target, 50.0f));
        _ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => LookCamera.Create(target, 0.0f, 91.0f, 1000.0f, 50.0f));
        _ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => LookCamera.Create(target, 0.0f, 10.0f, 1000.0f, 150.0f));
        _ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => LookCamera.Create(target, float.NaN, 10.0f, 1000.0f, 50.0f));
        Assert.AreEqual(350.0f, LookCamera.Create(target, -10.0f, 0.0f, 1000.0f, 50.0f).HeadingDegrees, 1e-3f, "A heading turns into 0 up to 360 degrees.");
    }

    [TestMethod]
    public void ALookStartsInTheRoomThatHoldsTheCamera_ElseInTheRoomThatHoldsTheTarget()
    {
        var level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0] ?? throw new InvalidOperationException("The level has a room.");
        Vector3 inside = Middle(5, 5, 512.0f);
        Vector3 alsoInside = Middle(8, 8, 512.0f);
        Vector3 inWall = Middle(0, 5, 512.0f);
        Vector3 overCeiling = Middle(5, 5, room.GetHighestCorner() + 1024.0f);

        Assert.AreSame(room, LookCamera.FromPoints(inside, alsoInside, 50.0f).FindStartRoom(level), "The camera is in the room.");
        Assert.AreSame(room, LookCamera.FromPoints(inWall, inside, 50.0f).FindStartRoom(level), "The camera is in a border wall, so the target's room counts.");
        Assert.IsNull(LookCamera.FromPoints(overCeiling, overCeiling + new Vector3(1024.0f, 0.0f, 0.0f), 50.0f).FindStartRoom(level), "Neither point is in the open space of a room.");
    }

    // The middle of a sector of the room at the origin, at a height in world units.
    private static Vector3 Middle(int x, int z, float height)
        => new((x + 0.5f) * Level.SectorSizeUnit, height, (z + 0.5f) * Level.SectorSizeUnit);

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.IsTrue(Vector3.Distance(expected, actual) < 0.5f, $"Expected {expected}, got {actual}.");
}
