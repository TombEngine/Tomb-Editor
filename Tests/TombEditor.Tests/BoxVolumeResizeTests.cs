using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Controls.Panel3D;
using TombEditor.Objects;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Tests;

/// <summary>The handles on the sides and the corners of a box volume: what is dragged follows the pointer and the opposite sides stay, however the box is turned.</summary>
[TestClass]
[DoNotParallelize]
public sealed class BoxVolumeResizeTests
{
    private static readonly Vector3 s_start = new(5000.0f, 512.0f, 5000.0f);

    [TestMethod]
    [DataRow(0.0f, 0.0f, 0.0f)]
    [DataRow(90.0f, 0.0f, 0.0f)]
    [DataRow(30.0f, 0.0f, 0.0f)]
    [DataRow(30.0f, 20.0f, 10.0f)]
    public void ADraggedSideMovesAlone_AndIsOneStep(float yaw, float pitch, float roll)
    {
        using var workspace = Workspace.Create();
        BoxVolumeInstance box = Add(workspace, new Vector3(1024.0f, 700.0f, 2048.0f), yaw, pitch, roll);
        Gizmo gizmo = CreateGizmo(workspace);

        for (int side = 0; side < 6; side++)
        {
            Vector3 size = box.Size;
            Vector3 dragged = MiddleOf(box, side);
            Vector3 opposite = MiddleOf(box, side ^ 1);
            Vector3 direction = Vector3.TransformNormal(GizmoBox.GetOutward(side), box.RotationMatrix);
            string? text = Drag(gizmo, side, direction * 1100.0f);

            float longer = box.Size[side / 2] - size[side / 2];
            Vector3 others = size;
            others[side / 2] = box.Size[side / 2];

            Assert.AreEqual(0.0f, box.Size[side / 2] % 512.0f, $"Side {side}: the length is {box.Size[side / 2]}.");
            Assert.IsTrue(MathF.Abs(longer - 1100.0f) <= 256.0f, $"Side {side} went {longer}.");
            Assert.AreEqual(others, box.Size, "The other lengths stay as they are, also off the grid.");
            AssertClose(opposite, MiddleOf(box, side ^ 1), $"the side opposite to {side}");
            AssertClose(dragged + direction * longer, MiddleOf(box, side), $"side {side}");
            Assert.AreEqual($"Size {"XYZ"[side / 2]} changed by {longer:0.##}", text);

            workspace.Undo.Undo();
            Assert.AreEqual(size, box.Size);
            Assert.AreEqual(s_start, box.Position);
            Assert.IsFalse(workspace.Undo.UndoPossible);
        }
    }

    [TestMethod]
    public void ASmallWay_ChangesNothing()
    {
        using var workspace = Workspace.Create();
        BoxVolumeInstance box = Add(workspace, new Vector3(700.0f));

        _ = Drag(CreateGizmo(workspace), 0, Vector3.UnitX * 200.0f);

        Assert.AreEqual(new Vector3(700.0f), box.Size);
        Assert.AreEqual(s_start, box.Position);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    [DataRow(1024.0f, -5000.0f, 512.0f)]
    [DataRow(128.0f, -5000.0f, 128.0f)]
    public void ASideStopsBeforeTheOppositeOne(float edge, float distance, float expected)
    {
        using var workspace = Workspace.Create();
        BoxVolumeInstance box = Add(workspace, new Vector3(edge));
        Vector3 opposite = MiddleOf(box, 1);

        _ = Drag(CreateGizmo(workspace), 0, Vector3.UnitX * distance);

        Assert.AreEqual(expected, box.Size.X);
        AssertClose(opposite, MiddleOf(box, 1), "the opposite side");
    }

    [TestMethod]
    public void WithBothSides_TheMiddleStays()
    {
        using var workspace = Workspace.Create();
        BoxVolumeInstance box = Add(workspace, new Vector3(1024.0f), 30.0f);

        workspace.Get<ObjectTransforms>().Resize(box, (box.Size, box.Position), new Vector3(1.0f, 0.0f, -1.0f), new Vector3(512.0f, 0.0f, 256.0f), 512.0f, bothSides: true);

        Assert.AreEqual(new Vector3(2048.0f, 1024.0f, 1536.0f), box.Size);
        Assert.AreEqual(s_start, box.Position);
    }

    [TestMethod]
    [DataRow(0.0f, 0.0f, 0.0f)]
    [DataRow(30.0f, 0.0f, 0.0f)]
    [DataRow(30.0f, 20.0f, 10.0f)]
    public void ADraggedCornerChangesWidthAndDepth_AndIsOneStep(float yaw, float pitch, float roll)
    {
        using var workspace = Workspace.Create();
        BoxVolumeInstance box = Add(workspace, new Vector3(2048.0f, 700.0f, 1024.0f), yaw, pitch, roll);
        Vector3 size = box.Size;
        Gizmo gizmo = CreateGizmo(workspace);

        for (int corner = 6; corner < GizmoBox.HandleCount; corner++)
        {
            Vector3 outward = GizmoBox.GetOutward(corner);
            Vector3 opposite = CornerOf(box, -outward);
            string? text = Drag(gizmo, corner, Vector3.TransformNormal(outward * new Vector3(1100.0f, 0.0f, 600.0f), box.RotationMatrix));

            Assert.AreEqual(new Vector3(3072.0f, 700.0f, 1536.0f), box.Size, $"Corner {corner}");
            AssertClose(opposite, CornerOf(box, -outward), $"the corner opposite to {corner}");
            Assert.AreEqual("Size X changed by 1024, Z by 512", text);

            workspace.Undo.Undo();
            Assert.AreEqual(size, box.Size);
            Assert.AreEqual(s_start, box.Position);
            Assert.IsFalse(workspace.Undo.UndoPossible);
        }
    }

    [TestMethod]
    public void AFlatBoxHasOnlyTheUpperCorners_AndASmallOneIsNotCovered()
    {
        using var workspace = Workspace.Create();
        BoxVolumeInstance box = Add(workspace, new Vector3(2048.0f, 128.0f, 2048.0f));
        Gizmo gizmo = CreateGizmo(workspace);
        GizmoBox flat = gizmo.GetPublicState().Box!.Value;

        for (int corner = 6; corner < GizmoBox.HandleCount; corner++)
            Assert.AreEqual(flat.GetAnchor(corner).Y > 0.0f, flat.HasHandle(corner), $"Corner {corner}");

        box.Size = new Vector3(256.0f);
        GizmoBox small = gizmo.GetPublicState().Box!.Value;

        for (int side = 0; side < 6; side++)
            Assert.IsTrue(small.GetHandle(side).Length() - (small.GetCubeSize(side) * 0.5f) > 128.0f, $"Side {side}");
    }

    [TestMethod]
    public void WhereTheViewIsLevel_ACornerChangesTheLengthThatIsSeen()
    {
        using var workspace = Workspace.Create();
        BoxVolumeInstance box = Add(workspace, new Vector3(1024.0f));
        Gizmo gizmo = CreateGizmo(workspace);
        BaseGizmo.PublicState state = gizmo.GetPublicState();
        Vector3 corner = state.Position + state.Box!.Value.GetHandle(6);

        (Ray Ray, Matrix4x4 View) LookAlongZ(Vector3 target)
        {
            Vector3 eye = target + new Vector3(0.0f, 0.0f, 20000.0f);

            return (new Ray(eye, -Vector3.UnitZ), Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY) * Matrix4x4.CreateOrthographic(1000.0f, 1000.0f, 10.0f, 100000.0f));
        }

        gizmo.BeginDrag(gizmo.DoPicking(LookAlongZ(corner).Ray) ?? throw new InvalidOperationException("There is no corner."));

        (Ray moved, Matrix4x4 view) = LookAlongZ(corner + new Vector3(1024.0f, 600.0f, 0.0f));
        _ = gizmo.MouseMoved(view, moved);
        gizmo.MouseUp();

        Assert.AreEqual(new Vector3(2048.0f, 1024.0f, 1024.0f), box.Size);
    }

    // The far upper corner of a tall box can be as high as the camera, though the view looks down: a small move of the pointer must not send it far away.
    [TestMethod]
    [DataRow(5.0f)]
    [DataRow(10.0f)]
    [DataRow(12.0f)]
    [DataRow(15.0f)]
    [DataRow(34.0f)]
    public void ACornerAsHighAsTheCamera_StaysAtThePointer(float tilt)
    {
        const float width = 1200.0f;
        const float height = 900.0f;

        using var workspace = Workspace.Create();
        BoxVolumeInstance box = Add(workspace, new Vector3(2048.0f));
        Gizmo gizmo = CreateGizmo(workspace);
        int dragged = 0;

        foreach (float tall in new[] { 1024.0f, 2048.0f, 3072.0f })
        {
            foreach (float distance in new[] { 4000.0f, 8000.0f, 12000.0f })
            {
                Reset();

                BaseGizmo.PublicState state = gizmo.GetPublicState();
                var camera = new ArcBallCamera(state.Position, tilt * MathF.PI / 180.0f, 0.6f, -1.57f, 1.57f, distance, 100.0f, 1000000.0f, 50.0f * MathF.PI / 180.0f);
                Matrix4x4 view = camera.GetViewProjectionMatrix(width, height);

                for (int corner = 6; corner < GizmoBox.HandleCount; corner++)
                {
                    var place = Vector4.Transform(new Vector4(state.Position + state.Box!.Value.GetHandle(corner), 1.0f), view);
                    var pixel = new Vector2(((place.X / place.W) + 1.0f) * width / 2.0f, (1.0f - (place.Y / place.W)) * height / 2.0f);

                    if (gizmo.DoPicking(Ray.GetPickRay(pixel, view, width, height)) is not { } picked)
                        continue;

                    foreach (float way in new[] { -10.0f, 10.0f })
                    {
                        gizmo.BeginDrag(picked);

                        if (gizmo.GetPublicState().ActiveMode == GizmoBox.GetMode(corner))
                        {
                            _ = gizmo.MouseMoved(view, Ray.GetPickRay(pixel, view, width, height));
                            _ = gizmo.MouseMoved(view, Ray.GetPickRay(pixel + new Vector2(0.0f, way), view, width, height));
                            dragged++;

                            Assert.IsTrue(MathF.Abs(box.Size.X - 2048.0f) < 1536.0f && MathF.Abs(box.Size.Z - 2048.0f) < 1536.0f, $"Height {tall}, distance {distance}, corner {corner}, {way} pixels: {box.Size}.");
                        }

                        gizmo.MouseUp();
                        Reset();
                    }
                }

                void Reset()
                {
                    box.Size = new Vector3(2048.0f, tall, 2048.0f);
                    box.Position = s_start;
                }
            }
        }

        Assert.IsTrue(dragged > 20, $"Only {dragged} corners were dragged.");
    }

    [TestMethod]
    public void AfterAResizeIntoTheWall_TheBoxStillMoves_AndAnUndoneDeleteBringsItBack()
    {
        using var workspace = Workspace.Create();
        BoxVolumeInstance box = Add(workspace, new Vector3(1024.0f));
        Gizmo gizmo = CreateGizmo(workspace);

        box.Position = new Vector3((workspace.Room.NumXSectors - 1.5f) * 1024.0f, 512.0f, 5000.0f);
        _ = Drag(gizmo, 0, Vector3.UnitX * 4096.0f);
        Assert.IsTrue(box.SectorPosition.X >= workspace.Room.NumXSectors, "The middle of the box is outside.");

        Vector3 above = box.Position + (Vector3.UnitY * 512.0f);
        workspace.Get<ObjectTransforms>().MoveTo(box, above, Vector3.Zero, canLeaveRoom: false);
        Assert.AreEqual(above, box.Position);

        workspace.Get<ObjectDeletion>().Delete([box]);
        Assert.IsNull(box.Room);
        workspace.Undo.Undo();
        Assert.AreSame(workspace.Room, box.Room);
    }

    // The place in the level has less digits than the one in the room.
    [TestMethod]
    public void ASmallWayOfATurnedBox_LeavesNoStep()
    {
        using var workspace = Workspace.Create();
        workspace.Room.Position = new VectorInt3(45, 256, 37);
        BoxVolumeInstance box = Add(workspace, new Vector3(1024.0f), 30.0f);
        Gizmo gizmo = CreateGizmo(workspace);

        _ = Drag(gizmo, 0, gizmo.GetPublicState().Box!.Value.Axes.X * 1024.0f);
        workspace.Undo.UndoClear();
        Vector3 position = box.Position;
        _ = Drag(gizmo, 0, Vector3.UnitX);

        Assert.AreEqual(position, box.Position);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AnArrow_MovesATurnedAndResizedBoxOnlyAlongItself()
    {
        using var workspace = Workspace.Create();
        workspace.Room.Position = new VectorInt3(45, 256, 37);
        BoxVolumeInstance box = Add(workspace, new Vector3(1024.0f), 30.0f);
        Gizmo gizmo = CreateGizmo(workspace);

        _ = Drag(gizmo, 0, gizmo.GetPublicState().Box!.Value.Axes.X * 1024.0f);

        Vector3 start = box.Position;
        BaseGizmo.PublicState state = gizmo.GetPublicState();
        Vector3 tip = new GizmoArrow(state.Position, Vector3.UnitY, state.Size, state.TranslationConeSize).ShaftEnd;

        gizmo.BeginDrag(gizmo.DoPicking(RayTo(tip, 2).Ray) ?? throw new InvalidOperationException("There is no arrow."));
        Assert.AreEqual(GizmoMode.TranslateY, gizmo.GetPublicState().ActiveMode);

        (Ray moved, Matrix4x4 view) = RayTo(tip + (Vector3.UnitY * 512.0f), 2);
        _ = gizmo.MouseMoved(view, moved);
        gizmo.MouseUp();

        Assert.IsTrue(box.Position.Y > start.Y);
        Assert.AreEqual(start with { Y = box.Position.Y }, box.Position);
    }

    // The gizmo has a radius of 1536, so the sides of the largest box here are where its rings and the tips of its arrows are.
    [TestMethod]
    [DataRow(32.0f)]
    [DataRow(1024.0f)]
    [DataRow(3072.0f)]
    [DataRow(3400.0f)]
    [DataRow(20000.0f)]
    public void EveryHandleCanBeGrabbed_AndTheArrowsAndRingsToo(float edge)
    {
        using var workspace = Workspace.Create();
        _ = Add(workspace, new Vector3(edge));
        Gizmo gizmo = CreateGizmo(workspace);
        BaseGizmo.PublicState state = gizmo.GetPublicState();

        GizmoBox box = state.Box!.Value;

        for (int handle = 0; handle < GizmoBox.HandleCount; handle++)
        {
            Assert.AreEqual(!GizmoBox.IsCorner(handle) || edge >= 768.0f, box.HasHandle(handle), "A narrow box has no handles on its corners.");

            if (!box.HasHandle(handle))
                continue;

            Assert.IsTrue(box.GetHandle(handle).Length() >= box.GetAnchor(handle).Length() - 0.01f, "The handle is never inside the box.");
            gizmo.BeginDrag(gizmo.DoPicking(RayTo(state.Position + box.GetHandle(handle), handle).Ray) ?? throw new InvalidOperationException($"There is no handle {handle}."));
            Assert.AreEqual(GizmoBox.GetMode(handle), gizmo.GetPublicState().ActiveMode);
            gizmo.MouseUp();
        }

        Vector3 tip = new GizmoArrow(state.Position, Vector3.UnitX, state.Size, 1.0f).ShaftEnd;
        gizmo.BeginDrag(gizmo.DoPicking(RayTo(tip, 0).Ray) ?? throw new InvalidOperationException("There is no arrow."));
        Assert.AreEqual(GizmoMode.TranslateX, gizmo.GetPublicState().ActiveMode);
        gizmo.MouseUp();

        var onRing = new Vector3(MathF.Cos(0.6f), 0.0f, -MathF.Sin(0.6f)) * state.Size;
        gizmo.BeginDrag(gizmo.DoPicking(RayTo(state.Position + onRing, 0).Ray) ?? throw new InvalidOperationException("There is no ring."));
        Assert.AreEqual(GizmoMode.RotateY, gizmo.GetPublicState().ActiveMode);
        gizmo.MouseUp();
    }

    [TestMethod]
    public void OnlyABoxHasTheseHandles()
    {
        using var workspace = Workspace.Create();
        var sphere = new SphereVolumeInstance { Position = s_start };
        _ = workspace.Room.AddObject(workspace.Level, sphere);
        workspace.Selection.SelectObject(sphere);

        BaseGizmo.PublicState state = CreateGizmo(workspace).GetPublicState();

        Assert.IsNull(state.Box);
        Assert.IsTrue(state.SupportScale);
    }

    private static BoxVolumeInstance Add(Workspace workspace, Vector3 size, float yaw = 0.0f, float pitch = 0.0f, float roll = 0.0f)
    {
        var box = new BoxVolumeInstance { Position = s_start, Size = size, RotationY = yaw, RotationX = pitch, Roll = roll };
        _ = workspace.Room.AddObject(workspace.Level, box);
        workspace.Selection.SelectObject(box);

        return box;
    }

    private static Gizmo CreateGizmo(Workspace workspace)
    {
        var view = Panel3DSettings.Read(workspace.Settings);

        return workspace.MakePanel<Gizmo>(() => view);
    }

    private static string? Drag(Gizmo gizmo, int handle, Vector3 way)
    {
        BaseGizmo.PublicState state = gizmo.GetPublicState();
        GizmoBox box = state.Box!.Value;
        Vector3 start = state.Position + box.GetHandle(handle);

        gizmo.BeginDrag(gizmo.DoPicking(RayTo(start, handle, box.Axes).Ray) ?? throw new InvalidOperationException($"There is no handle {handle}."));

        // The pointer goes there in two moves, as the middle of the box is another one after the first.
        foreach (float part in new[] { 0.6f, 1.0f })
        {
            (Ray moved, Matrix4x4 view) = RayTo(start + way * part, handle, box.Axes);
            _ = gizmo.MouseMoved(view, moved);
        }

        string? text = gizmo.DescribeDrag();
        gizmo.MouseUp();

        return text;
    }

    // Looks at a handle from its own end of the box, from above or below; at the ones on the top and the bottom from the side.
    private static (Ray Ray, Matrix4x4 View) RayTo(Vector3 target, int handle, GizmoAxes? axes = null)
    {
        GizmoAxes of = axes ?? GizmoAxes.World;
        bool isTopOrBottom = handle is 2 or 3;
        bool isLowerCorner = GizmoBox.IsCorner(handle) && ((handle - 6) & 2) != 0;
        Vector3 from = isTopOrBottom ? of.X : isLowerCorner ? -of.Y : of.Y;
        Vector3 up = isTopOrBottom ? of.Y : of.X;
        Vector3 eye = target + from * 20000.0f;

        return (new Ray(eye, -from), Matrix4x4.CreateLookAt(eye, target, up) * Matrix4x4.CreateOrthographic(1000.0f, 1000.0f, 10.0f, 100000.0f));
    }

    private static Vector3 CornerOf(BoxVolumeInstance box, Vector3 outward)
        => Vector3.Transform(box.Size * outward * 0.5f, box.RotationPositionMatrix);

    private static Vector3 MiddleOf(BoxVolumeInstance box, int side)
    {
        Vector3 local = Vector3.Zero;
        local[side / 2] = box.Size[side / 2] * (side % 2 == 0 ? 0.5f : -0.5f);

        return Vector3.Transform(local, box.RotationPositionMatrix);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual, string what)
        => Assert.IsTrue(Vector3.Distance(expected, actual) < 0.1f, $"The place of {what} is {actual} and not {expected}.");
}
