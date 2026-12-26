using System.Numerics;
using TombEditor.Navigation;
using TombEditor.Viewport;
using TombLib.Graphics;

namespace TombEditor.Tests.Viewport;

/// <summary>
/// The camera that is read from the matrix of a frame: the numbers of known directions, and the same numbers for the same view whichever camera of the editor made the matrix, although the
/// cameras store their position, direction and angles with different meanings.
/// </summary>
[TestClass]
public sealed class ViewCameraTests
{
    private const float HalfTurn = MathF.PI;
    private const float FieldOfView = 50.0f;

    private static readonly Vector3 s_target = new(61440.0f, -2048.0f, 20480.0f);

    [TestMethod]
    [DataRow(0.0f, 0.0f, 0.0f, 0.0f, 1.0f, DisplayName = "North is the higher z")]
    [DataRow(90.0f, 0.0f, 1.0f, 0.0f, 0.0f, DisplayName = "East is the higher x")]
    [DataRow(180.0f, 0.0f, 0.0f, 0.0f, -1.0f, DisplayName = "South")]
    [DataRow(270.0f, 0.0f, -1.0f, 0.0f, 0.0f, DisplayName = "West")]
    [DataRow(0.0f, 45.0f, 0.0f, -0.70711f, 0.70711f, DisplayName = "A positive pitch looks down")]
    [DataRow(90.0f, -30.0f, 0.86603f, 0.5f, 0.0f, DisplayName = "A negative pitch looks up")]
    public void AKnownDirectionHasItsAngles_AndTheyAreThoseOfTheLook(float heading, float pitch, float x, float y, float z)
    {
        LookCamera look = LookCamera.Create(s_target, heading, pitch, 4096.0f, FieldOfView);
        ViewCamera camera = ViewCamera.FromViewProjection(look.GetViewProjection(640, 480));

        AssertNear(new Vector3(x, y, z), camera.Direction, 0.0005f);
        AssertNear(look.Position, camera.Position, 1.0f);
        Assert.AreEqual(0.0f, Turn(heading, camera.HeadingDegrees), 0.02f);
        Assert.AreEqual(pitch, camera.PitchDegrees, 0.02f);
        Assert.AreEqual(FieldOfView, camera.FieldOfViewDegrees, 0.01f);
        Assert.AreEqual(0.0f, camera.RollDegrees, 0.02f);
    }

    [TestMethod]
    [DataRow(0.6f, 0.4f)]
    [DataRow(-0.9f, 2.5f)]
    [DataRow(1.2f, -1.9f)]
    public void TheOrbitCameraAndTheFlyCameraOfOneViewAreReadAlike(float rotationX, float rotationY)
    {
        var orbit = new ArcBallCamera(s_target, rotationX, rotationY + HalfTurn, -1.57f, 1.57f, 5000.0f, 10.0f, 100000.0f, 0.9f);

        // As the 3D view makes the fly camera when the fly mode starts.
        var fly = new FreeCamera(orbit.GetPosition(), orbit.RotationX, orbit.RotationY - HalfTurn, -1.57f, 1.57f, 0.9f);
        ViewCamera orbiting = ViewCamera.FromViewProjection(orbit.GetViewProjectionMatrix(800.0f, 600.0f));
        ViewCamera flying = ViewCamera.FromViewProjection(fly.GetViewProjectionMatrix(800.0f, 600.0f));

        AssertNear(orbit.GetPosition(), orbiting.Position, 1.0f);
        AssertNear(Vector3.Normalize(s_target - orbit.GetPosition()), orbiting.Direction, 0.0005f);
        AssertNear(orbiting.Position, flying.Position, 1.0f);
        AssertNear(orbiting.Direction, flying.Direction, 0.0005f);
        Assert.AreEqual(0.0f, Turn(orbiting.HeadingDegrees, flying.HeadingDegrees), 0.05f);
        Assert.AreEqual(orbiting.PitchDegrees, flying.PitchDegrees, 0.05f);
        Assert.AreEqual(orbiting.FieldOfViewDegrees, flying.FieldOfViewDegrees, 0.01f);
    }

    [TestMethod]
    public void ZoomingMovesThePositionAndNotTheDirection()
    {
        var orbit = new ArcBallCamera(s_target, 0.6f, 0.4f, -1.57f, 1.57f, 5000.0f, 10.0f, 100000.0f, 0.9f);
        ViewCamera far = ViewCamera.FromViewProjection(orbit.GetViewProjectionMatrix(800.0f, 600.0f));

        orbit.Distance = 2000.0f;

        ViewCamera near = ViewCamera.FromViewProjection(orbit.GetViewProjectionMatrix(800.0f, 600.0f));

        Assert.AreEqual(3000.0f, Vector3.Distance(far.Position, near.Position), 1.0f);
        AssertNear(far.Direction, near.Direction, 0.0005f);
    }

    [TestMethod]
    public void ATiltedCameraHasItsRoll()
    {
        LookCamera look = LookCamera.Create(Vector3.Zero, 30.0f, 20.0f, 4096.0f, FieldOfView);

        // The picture turns to the left when the camera is tilted to its right side.
        Matrix4x4 tilted = look.GetViewProjection(512, 512) * Matrix4x4.CreateRotationZ(25.0f * MathF.PI / 180.0f);
        ViewCamera camera = ViewCamera.FromViewProjection(tilted);

        Assert.AreEqual(25.0f, camera.RollDegrees, 0.05f);
        Assert.AreEqual(30.0f, camera.HeadingDegrees, 0.05f);
        Assert.AreEqual(20.0f, camera.PitchDegrees, 0.05f);
    }

    private static float Turn(float from, float to)
        => MathF.IEEERemainder(to - from, 360.0f);

    private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance)
        => Assert.IsTrue(Vector3.Distance(expected, actual) <= tolerance, $"Expected {expected}, got {actual}.");
}
