using System.Numerics;
using TombEditor.Controls.Panel3D;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Tests;

/// <summary>A drag of the gizmo is one undo step, and a click on it that drags nothing is none.</summary>
[TestClass]
[DoNotParallelize]
public sealed class GizmoUndoTests
{
    private static readonly Matrix4x4 s_camera
        = Matrix4x4.CreateLookAt(new Vector3(0.0f, 8000.0f, 1000.0f), Vector3.Zero, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView(1.0f, 1.0f, 10.0f, 100000.0f);

    [TestMethod]
    public void ADrag_IsOneStep_AndAClickIsNone()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var light = new LightInstance(LightType.Point) { Position = new Vector3(3072.0f, 512.0f, 3072.0f) };

        _ = editor.SelectedRoom.AddObject(editor.Level, light);
        editor.SelectedObject = light;

        var view = Panel3DSettings.Read(editor.Settings);
        var gizmo = editor.MakePanel<Gizmo>(() => view);
        Vector3 start = light.Position;
        Vector3 origin = light.Position + light.Room.WorldPos;
        PickingResultGizmo cone = Pick(gizmo, origin, view.GizmoSize);

        gizmo.BeginDrag(cone);
        gizmo.MouseUp();

        Assert.IsFalse(editor.UndoManager.UndoPossible, "A click moves nothing.");

        gizmo.BeginDrag(cone);

        foreach (float distance in new[] { 4000.0f, 6000.0f, 9000.0f })
            _ = gizmo.MouseMoved(s_camera, Down(origin + new Vector3(distance, 0.0f, 0.0f)));

        gizmo.MouseUp();

        Vector3 end = light.Position;

        Assert.AreNotEqual(start.X, end.X);

        editor.UndoManager.Undo();

        Assert.AreEqual(start, light.Position);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(end, light.Position);
    }

    // The tip of the arrow of the X axis, seen from above; the rings of the rotation lie inside it.
    private static PickingResultGizmo Pick(Gizmo gizmo, Vector3 origin, float size)
        => gizmo.DoPicking(Down(new GizmoArrow(origin, Vector3.UnitX, size, 1.0f).ShaftEnd)) ?? throw new InvalidOperationException("The gizmo has no arrow along X.");

    private static Ray Down(Vector3 position)
        => new(position + new Vector3(0.0f, 20000.0f, 0.0f), -Vector3.UnitY);
}
