#nullable enable

using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.TombEngine;

/// <summary>
/// The boxes of objects that reach further from the origin than the 16 bits of a static mesh in the level file: the engine makes a sphere of the visibility box (its center, and half its
/// diagonal) and draws the static when the sphere touches the view, so a box that is cut to a plate beside the mesh hides a mesh that is in view.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ObjectBoxTests
{
    private static readonly WadStaticId s_hillId = new(1);

    [TestMethod]
    [DataRow(0.0f)]
    [DataRow(70.0f)]
    [DataRow(-34.0f)]
    public void AFarStaticIsDrawnWhileItsMeshIsInView_WhereverTheCameraTurns(float turn)
    {
        // The mesh lies 39 to 97 sectors east of its origin, where the camera is, and is seen between 6 and 37 degrees north of east.
        TombEngineStaticMesh hill = CompileHill(new Vector3(39936, 0, 10000), new Vector3(99328, 6000, 30000));

        float angle = turn * MathF.PI / 180.0f;
        var view = new Vector3(MathF.Cos(angle), 0.0f, MathF.Sin(angle));

        Assert.IsTrue(IsDrawn(hill.VisibilityBox, new Vector3(0, -1000, 0), view), $"The hill is in the view that is turned by {turn} degrees.");
    }

    [TestMethod]
    public void ABoxThatFitsIsWrittenAsItIs()
    {
        TombEngineStaticMesh hill = CompileHill(new Vector3(-32768, 0, -300), new Vector3(32767, 6000, 60));

        Assert.AreEqual((-32768, 32767), (hill.VisibilityBox.X1, hill.VisibilityBox.X2));
        Assert.AreEqual((-6000, 0), (hill.VisibilityBox.Y1, hill.VisibilityBox.Y2));
        Assert.AreEqual((-300, 60), (hill.VisibilityBox.Z1, hill.VisibilityBox.Z2));
    }

    [TestMethod]
    public void TheCollisionBoxKeepsThePartThatFits()
    {
        TombEngineStaticMesh hill = CompileHill(new Vector3(-100, 0, -300), new Vector3(99328, 6000, 60));

        Assert.AreEqual((-100, 32767), (hill.CollisionBox.X1, hill.CollisionBox.X2));
        Assert.AreEqual((-6000, 0), (hill.CollisionBox.Y1, hill.CollisionBox.Y2));
        Assert.AreEqual((-300, 60), (hill.CollisionBox.Z1, hill.CollisionBox.Z2));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine)]
    [DataRow(TRVersion.Game.TR4)]
    public void AStaticThatReachesTooFarIsAWarning_AndOneThatFitsIsNone(TRVersion.Game version)
    {
        Assert.AreEqual(0, Warnings(version, 32767).Length);

        string[] warnings = Warnings(version, 99328);

        Assert.AreEqual(1, warnings.Length);
        StringAssert.Contains(warnings[0], "99328 units");
        StringAssert.Contains(warnings[0], "holds 32767");
        StringAssert.EndsWith(warnings[0], ObjectReach.SplitAdvice);
    }

    [TestMethod]
    public void AClassicMoveableThatReachesTooFarIsOneWarning_HoweverManyKeyFramesDo()
    {
        Level level = CompileLevels.Build(static builder => _ = builder.AddRoom("Hall", 6, 6), TRVersion.Game.TR4);

        foreach (WadKeyFrame frame in Lara(level).Animations.SelectMany(static animation => animation.KeyFrames))
            frame.BoundingBox = new BoundingBox(new Vector3(-10), new Vector3(10, 40000, 10));

        Assert.AreEqual(1, CompiledLevel.Compile(level, static _ => string.Empty).Warnings.Count(static warning => warning.Contains("40000 units", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheBoxOfAKeyFrameIsWrittenInFull()
    {
        var box = new BoundingBox(new Vector3(-50000, -40000, -10), new Vector3(70000, 200, 90000));
        TombEngineMoveable moveable = Compile(level => Lara(level).Animations[0].KeyFrames[0].BoundingBox = box, compiler => List<TombEngineMoveable>(compiler, "_moveables")[0]);
        TombEngineKeyFrame frame = moveable.Animations[0].KeyFrames[0];

        Assert.AreEqual(new Vector3(10000, 19900, 44995), frame.BoundingBox.Center);
        Assert.AreEqual(new Vector3(60000, -20100, 45005), frame.BoundingBox.Extents);
    }

    private static TombEngineStaticMesh CompileHill(Vector3 lowest, Vector3 highest)
    {
        // A static holds the top in the minimum of its boxes.
        var box = new BoundingBox(new Vector3(lowest.X, highest.Y, lowest.Z), new Vector3(highest.X, lowest.Y, highest.Z));

        return Compile(
            level => SetBoxes(level, box),
            compiler => List<TombEngineStaticMesh>(compiler, "_staticMeshes").Single(static mesh => mesh.ObjectID == s_hillId.TypeId));
    }

    private static string[] Warnings(TRVersion.Game version, float reach)
    {
        Level level = CompileLevels.Build(static builder => _ = builder.AddRoom("Hall", 6, 6), version);

        SetBoxes(level, new BoundingBox(new Vector3(-10, 500, -10), new Vector3(reach, 0, 10)));

        return [.. CompiledLevel.Compile(level, static _ => string.Empty).Warnings.Where(static warning => warning.Contains("reaches", StringComparison.Ordinal))];
    }

    private static void SetBoxes(Level level, BoundingBox box)
    {
        WadStatic hill = Wad(level).Statics[s_hillId];

        hill.VisibilityBox = box;
        hill.CollisionBox = box;
    }

    private static T Compile<T>(Action<Level> change, Func<object, T> read)
    {
        Level level = CompileLevels.Build(static builder => _ = builder.AddRoom("Hall", 6, 6), TRVersion.Game.TombEngine);
        T? result = default;

        change(level);

        _ = CompiledLevel.Compile(level, compiler =>
        {
            result = read(compiler);
            return string.Empty;
        });

        return result ?? throw new InvalidOperationException("The compiler was not read.");
    }

    // The test of the engine: Frustum::SphereInFrustum with the sphere of GameBoundingBox::ToLocalBoundingSphere, for a static that is not turned or scaled at the origin of the world.
    private static bool IsDrawn(TombEngineBoundingBox box, Vector3 camera, Vector3 view)
    {
        const float HalfView = 40.0f * MathF.PI / 180.0f;

        var low = new Vector3(box.X1, box.Y1, box.Z1);
        var high = new Vector3(box.X2, box.Y2, box.Z2);
        Vector3 center = (low + high) / 2 - camera;
        float radius = ((high - low) / 2).Length();
        var side = Vector3.Cross(view, Vector3.UnitY);

        foreach (Vector3 across in new[] { side, -side, Vector3.UnitY, -Vector3.UnitY })
        {
            Vector3 inward = view * MathF.Sin(HalfView) + across * MathF.Cos(HalfView);

            if (Vector3.Dot(inward, center) <= -radius)
                return false;
        }

        return Vector3.Dot(view, center) > -radius;
    }

    private static List<T> List<T>(object compiler, string field)
        => (List<T>)CompilerStateText.RequiredField(compiler, field);

    private static Wad2 Wad(Level level)
        => level.Settings.Wads[0].Wad;

    private static WadMoveable Lara(Level level)
        => Wad(level).Moveables[WadMoveableId.Lara];
}
