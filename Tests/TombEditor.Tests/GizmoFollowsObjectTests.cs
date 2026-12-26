using System.Numerics;
using TombEditor.Controls.Panel3D;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Tests;

/// <summary>The arrows of the gizmo along the grid, and along the selected object when the setting says so, and the words that tell what a drag has changed.</summary>
[TestClass]
[DoNotParallelize]
public sealed class GizmoFollowsObjectTests
{
    private static readonly Vector3 s_start = new(5000.0f, 512.0f, 5000.0f);

    private static readonly Matrix4x4 s_camera
        = Matrix4x4.CreateLookAt(new Vector3(0.0f, 8000.0f, 1000.0f), Vector3.Zero, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView(1.0f, 1.0f, 10.0f, 100000.0f);

    [TestMethod]
    public void AlongTheGrid_AnObjectMovesOnTheGrid_HoweverItIsTurned()
    {
        using var workspace = Workspace.Create();
        StaticInstance item = Add(workspace, new StaticInstance { RotationY = 30.0f });
        Gizmo gizmo = CreateGizmo(workspace, follows: false);

        Assert.IsTrue(gizmo.GetPublicState().ArrowAxes.IsWorld);
        Assert.IsTrue(gizmo.GetPublicState().ScaleAxes.IsWorld);

        string? text = Drag(gizmo, item, Vector3.UnitX, 1100.0f);

        Assert.AreEqual(s_start with { X = 6144.0f }, item.Position);
        Assert.AreEqual("Moved by 1144 along X", text);
        Assert.IsNull(gizmo.DescribeDrag());
    }

    [TestMethod]
    public void AlongTheObject_ItMovesInWholeStepsInItsOwnDirection()
    {
        using var workspace = Workspace.Create();
        StaticInstance item = Add(workspace, new StaticInstance { RotationY = 30.0f });
        Gizmo gizmo = CreateGizmo(workspace, follows: true);
        Vector3 direction = Vector3.TransformNormal(Vector3.UnitX, item.RotationMatrix);

        string? text = Drag(gizmo, item, direction, 1100.0f);

        Assert.IsTrue(Vector3.Distance(s_start + direction * 1024.0f, item.Position) < 0.1f, $"The object is at {item.Position}.");
        Assert.AreEqual("Moved by 1024 along its own X", text);

        workspace.Undo.Undo();
        Assert.AreEqual(s_start, item.Position);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AlongTheObject_AQuarterTurnKeepsToTheGrid()
    {
        using var workspace = Workspace.Create();
        StaticInstance item = Add(workspace, new StaticInstance { RotationY = 90.0f });
        Gizmo gizmo = CreateGizmo(workspace, follows: true);

        // The X axis of the object points along negative Z.
        _ = Drag(gizmo, item, -Vector3.UnitZ, 1100.0f);

        Assert.AreEqual(s_start with { Z = 4096.0f }, item.Position);
    }

    [TestMethod]
    [DataRow(LightType.Point, false)]
    [DataRow(LightType.Shadow, false)]
    [DataRow(LightType.Effect, false)]
    [DataRow(LightType.FogBulb, false)]
    [DataRow(LightType.Sun, true)]
    [DataRow(LightType.Spot, true)]
    public void OnlyALightWithADirectionTurnsTheArrows(LightType type, bool follows)
    {
        using var workspace = Workspace.Create();
        LightInstance light = Add(workspace, new LightInstance(type) { RotationX = 20.0f, RotationY = 30.0f });
        GizmoAxes axes = CreateGizmo(workspace, follows: true).GetPublicState().ArrowAxes;

        Assert.AreEqual(!follows, axes.IsWorld);

        if (follows)
            Assert.IsTrue(Vector3.Distance(Vector3.TransformNormal(Vector3.UnitZ, light.RotationMatrix), axes.Z) < 0.001f);
    }

    [TestMethod]
    public void AnObjectThatCannotTurnKeepsTheArrowsOfTheGrid()
    {
        using var workspace = Workspace.Create();
        _ = Add(workspace, new SinkInstance());

        Assert.IsTrue(CreateGizmo(workspace, follows: true).GetPublicState().ArrowAxes.IsWorld);
    }

    [TestMethod]
    public void TheWordsOfATurnTellTheTurnOfTheObject()
    {
        using var workspace = Workspace.Create();
        StaticInstance item = Add(workspace, new StaticInstance { RotationY = 350.0f });
        Gizmo gizmo = CreateGizmo(workspace, follows: false);
        Vector3 origin = item.Position + item.Room.WorldPos;
        float radius = Panel3DSettings.Read(workspace.Settings).GizmoSize;

        // On the ring of the Y axis between two arrows, a good quarter further round the ring. The object turns in steps of 45 degrees.
        gizmo.BeginDrag(gizmo.DoPicking(Down(origin + OnRing(0.6f, radius))) ?? throw new InvalidOperationException("The gizmo has no ring there."));
        _ = gizmo.MouseMoved(s_camera, Down(origin + OnRing(0.6f + 1.7f, radius)));

        float turned = item.RotationY - 350.0f + (item.RotationY < 180.0f ? 360.0f : 0.0f);

        Assert.AreNotEqual(0.0f, turned);
        Assert.AreEqual($"Turned by {turned:0.##} degrees around Y", gizmo.DescribeDrag());
    }

    private static Vector3 OnRing(float angle, float radius)
        => new(MathF.Cos(angle) * radius, 0.0f, -MathF.Sin(angle) * radius);

    private static T Add<T>(Workspace workspace, T instance) where T : PositionBasedObjectInstance
    {
        instance.Position = s_start;
        _ = workspace.Room.AddObject(workspace.Level, instance);
        workspace.Selection.SelectObject(instance);

        return instance;
    }

    private static Gizmo CreateGizmo(Workspace workspace, bool follows)
    {
        workspace.Settings.SetAsync(GizmoSettings.ArrowsFollowObject, follows).Wait();
        var view = Panel3DSettings.Read(workspace.Settings);

        return workspace.MakePanel<Gizmo>(() => view);
    }

    // Drags the arrow that points in a direction, seen from above, and gives the words at the end of the way.
    private static string? Drag(Gizmo gizmo, PositionBasedObjectInstance instance, Vector3 direction, float distance)
    {
        BaseGizmo.PublicState state = gizmo.GetPublicState();
        Vector3 tip = new GizmoArrow(state.Position, direction, state.Size, 1.0f).ShaftEnd;

        gizmo.BeginDrag(gizmo.DoPicking(Down(tip)) ?? throw new InvalidOperationException($"The gizmo has no arrow along {direction}."));
        _ = gizmo.MouseMoved(s_camera, Down(tip + direction * distance));

        string? text = gizmo.DescribeDrag();
        gizmo.MouseUp();

        return text;
    }

    private static Ray Down(Vector3 position)
        => new(position + new Vector3(0.0f, 20000.0f, 0.0f), -Vector3.UnitY);
}
