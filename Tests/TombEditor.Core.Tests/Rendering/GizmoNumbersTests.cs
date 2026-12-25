using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using TestSupport;
using TombEditor.Tests.Characterization;
using TombLib;
using TombLib.Graphics;
using TombLib.Rendering.Preview;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// What the gizmo of all editors picks, what a drag of each handle gives, and where its handles are drawn, for a gizmo whose handles follow the axes of the world. The kinds of targets of Tomb Editor
/// are among the cases: an object with a scale, a volume, whose width and depth swap when it is turned by a quarter, and the corner of a ghost block under a ceiling, whose arrow points down.
/// </summary>
[TestClass]
public sealed class GizmoNumbersTests
{
    private const string Letters = ".xyzCABXYZ";
    private const string NumberFormat = "F1";

    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Core.Tests", "Characterization", "Goldens");

    private static readonly (string Name, RecordedGizmo Gizmo)[] s_cases =
    [
        ("everything", new()),
        ("everything, turned", new() { AngleX = 0.4f, AngleY = 1.1f, AngleZ = -0.7f }),
        ("a volume that is turned by a quarter", new() { AngleX = 0.0f, AngleY = MathF.PI / 2.0f, Sizes = new(1024.0f, 512.0f, 256.0f) }),
        ("a volume that is turned by half", new() { AngleY = MathF.PI, Sizes = new(1024.0f, 512.0f, 256.0f) }),
        ("a ghost block", new() { Kind = TargetKind.GhostBlock, Length = 384.0f }),
        ("a ghost block under a ceiling", new() { Kind = TargetKind.GhostBlock, Length = 384.0f, IsUpsideDown = true }),
        ("everything, upside down", new() { IsUpsideDown = true })
    ];

    [TestMethod]
    public void WhatAGizmoAlongTheWorldPicksDragsAndDrawsStaysTheSame()
    {
        var text = new StringBuilder();

        foreach (var (name, gizmo) in s_cases)
        {
            _ = text.AppendLine("## " + name);
            AppendPicks(text, gizmo);
            AppendDrags(text, gizmo);
            AppendVertices(text, gizmo);
        }

        Golden.Verify(s_goldens, "Gizmo", text.ToString());
    }

    /// <summary>A gizmo that follows its target, seen by a camera that is turned with the target, is the gizmo along the world: in what it picks, in what a drag gives and in what is drawn.</summary>
    [TestMethod]
    public void HandlesThatFollowTheTargetAreThoseOfTheWorldTurnedWithIt()
    {
        var turn = Quaternion.CreateFromYawPitchRoll(0.8f, -0.5f, 0.3f);
        var straight = new RecordedGizmo { HasRings = false, Sizes = new(4.0f, 2.0f, 1.0f) };

        // The quarter turn would swap the scales of X and Z if the handles stayed along the world.
        var turned = new RecordedGizmo { HasRings = false, Sizes = straight.Sizes, Turn = turn, FollowsTarget = true, AngleY = MathF.PI / 2.0f };
        HashSet<GizmoMode> found = [];

        foreach (var view in new[] { new View(0.5f, 0.4f), new View(2.6f, -0.9f) })
        {
            for (int row = 0; row < 60; row++)
            {
                for (int column = 0; column < 60; column++)
                {
                    float x = (column - 30) / 30.0f;
                    float y = (30 - row) / 30.0f;
                    var mode = Pick(straight, view.RayAt(x, y));

                    Assert.AreEqual(mode, Pick(turned, TurnRay(view.RayAt(x, y), turn)));

                    if (mode == GizmoMode.None || !found.Add(mode))
                        continue;

                    var expected = Drag(straight, view.Projection, view.RayAt(x, y), view.RayAt(x + 0.1f, y + 0.15f));
                    var actual = Drag(turned, Around(turn) * view.Projection, TurnRay(view.RayAt(x, y), turn), TurnRay(view.RayAt(x + 0.1f, y + 0.15f), turn));

                    Assert.AreEqual(0.0f, Vector3.Distance(Vector3.Transform(expected.Moved, turn), actual.Moved), 0.05f, mode + " moves along its own axis.");
                    Assert.AreEqual(0.0f, Vector3.Distance(expected.Scaled, actual.Scaled), 0.0005f, mode + " scales its own axis.");
                    Assert.AreNotEqual(0.0f, expected.Moved.Length() + expected.Scaled.Length(), mode.ToString());
                }
            }
        }

        Assert.AreEqual(6, found.Count);

        var device = new RecordingDevice();
        using var renderer = new GizmoRenderer(device);

        renderer.Render(device, straight.GetPublicState(), Matrix4x4.Identity);
        var world = MemoryMarshal.Cast<byte, Vertex>(device.Written("GizmoVertices")).ToArray();
        renderer.Render(device, turned.GetPublicState(), Matrix4x4.Identity);
        var following = MemoryMarshal.Cast<byte, Vertex>(device.Written("GizmoVertices")).ToArray();

        Assert.AreEqual(world.Length, following.Length);

        // A tube is round, so its corners may lie elsewhere on it: the boxes of the handles along the axes of the target are compared.
        foreach (uint color in world.Select(static vertex => vertex.Color).Distinct())
        {
            var expected = world.Where(vertex => vertex.Color == color).Select(static vertex => vertex.Position - RecordedGizmo.Start).ToList();
            var actual = following.Where(vertex => vertex.Color == color).Select(vertex => Vector3.Transform(vertex.Position - RecordedGizmo.Start, Quaternion.Conjugate(turn))).ToList();

            Assert.AreEqual(0.0f, Vector3.Distance(expected.Aggregate(Vector3.Min), actual.Aggregate(Vector3.Min)), 10.0f);
            Assert.AreEqual(0.0f, Vector3.Distance(expected.Aggregate(Vector3.Max), actual.Aggregate(Vector3.Max)), 10.0f);
        }
    }

    [TestMethod]
    public void ArrowsAndScaleHandlesFollowTheTargetApart()
    {
        var gizmo = new RecordedGizmo { Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.0f), FollowsTarget = true, ArrowsStay = true };
        var state = gizmo.GetPublicState();

        Assert.IsTrue(state.ArrowAxes.IsWorld);
        Assert.IsFalse(state.ScaleAxes.IsWorld);
    }

    private static (Vector3 Moved, Vector3 Scaled) Drag(RecordedGizmo gizmo, Matrix4x4 projection, Ray from, Ray to)
    {
        gizmo.Reset();
        gizmo.ActivateGizmo(gizmo.DoPicking(from)!);
        _ = gizmo.MouseMoved(projection, to);
        _ = gizmo.MouseUp();

        var result = (gizmo.Moved, gizmo.Scaled);
        gizmo.Reset();

        return result;
    }

    private static Ray TurnRay(Ray ray, Quaternion turn)
        => new(RecordedGizmo.Start + Vector3.Transform(ray.Position - RecordedGizmo.Start, turn), Vector3.Transform(ray.Direction, turn));

    private static Matrix4x4 Around(Quaternion turn)
        => Matrix4x4.CreateTranslation(-RecordedGizmo.Start) * Matrix4x4.CreateFromQuaternion(Quaternion.Conjugate(turn)) * Matrix4x4.CreateTranslation(RecordedGizmo.Start);

    // One letter per ray of a grid over the view: x, y and z are the arrows, A, B and C the rings of X, Y and Z, and X, Y and Z the scale handles.
    private static void AppendPicks(StringBuilder text, RecordedGizmo gizmo)
    {
        foreach (var view in new[] { new View(0.5f, 0.4f), new View(2.6f, -0.9f) })
        {
            _ = text.AppendLine(CultureInfo.InvariantCulture, $"picks from {view.Yaw} {view.Pitch}");

            for (int row = 0; row < 25; row++)
            {
                for (int column = 0; column < 49; column++)
                    _ = text.Append(Letters[(int)Pick(gizmo, view.RayAt((column - 24) / 24.0f, (12 - row) / 12.0f))]);

                _ = text.AppendLine();
            }
        }
    }

    private static void AppendDrags(StringBuilder text, RecordedGizmo gizmo)
    {
        foreach (var view in new[] { new View(0.5f, 0.4f), new View(2.6f, -0.9f) })
        {
            HashSet<GizmoMode> done = [];

            for (int row = 0; row < 100; row++)
            {
                for (int column = 0; column < 100; column++)
                {
                    float x = (column - 50) / 50.0f;
                    float y = (50 - row) / 50.0f;
                    var ray = view.RayAt(x, y);

                    if (gizmo.DoPicking(ray) is not { } hit)
                        continue;

                    var mode = Pick(gizmo, ray);

                    if (!done.Add(mode))
                        continue;

                    gizmo.Reset();
                    _ = gizmo.DoPicking(ray);
                    gizmo.ActivateGizmo(hit);
                    _ = text.AppendLine(CultureInfo.InvariantCulture, $"drag {mode} from {view.Yaw} {view.Pitch}");

                    foreach (var (right, up) in new[] { (0.0f, 0.0f), (0.05f, 0.0f), (0.2f, 0.1f), (-0.1f, 0.3f), (-0.3f, -0.4f) })
                    {
                        gizmo.Calls.Clear();
                        _ = gizmo.MouseMoved(view.Projection, view.RayAt(x + right, y + up));
                        _ = text.AppendLine("  " + string.Join(", ", gizmo.Calls));
                    }

                    _ = gizmo.MouseUp();
                    gizmo.Reset();
                }
            }
        }
    }

    private static void AppendVertices(StringBuilder text, RecordedGizmo gizmo)
    {
        var device = new RecordingDevice();
        using var renderer = new GizmoRenderer(device);

        renderer.Render(device, gizmo.GetPublicState(), Matrix4x4.Identity);

        // The handles differ in their colours, so the box of each colour is the box of a handle, of its ring and of its arrow.
        var vertices = MemoryMarshal.Cast<byte, Vertex>(device.Written("GizmoVertices"));
        _ = text.AppendLine(CultureInfo.InvariantCulture, $"{vertices.Length} vertices");

        foreach (uint color in vertices.ToArray().Select(static vertex => vertex.Color).Distinct())
        {
            var ofColor = vertices.ToArray().Where(vertex => vertex.Color == color).Select(static vertex => vertex.Position).ToList();
            var sum = ofColor.Aggregate(Vector3.Zero, static (total, position) => total + (position / 1000.0f));

            _ = text.AppendLine(CultureInfo.InvariantCulture,
                $"  {color:X8} {ofColor.Count} from {Text(ofColor.Aggregate(Vector3.Min))} to {Text(ofColor.Aggregate(Vector3.Max))}, sum {Text(sum)}");
        }
    }

    private static GizmoMode Pick(RecordedGizmo gizmo, Ray ray)
    {
        if (gizmo.DoPicking(ray) is not { } hit)
            return GizmoMode.None;

        gizmo.ActivateGizmo(hit);
        var mode = gizmo.GetPublicState().ActiveMode;
        _ = gizmo.MouseUp();

        return mode;
    }

    private static string Text(Vector3 value)
        => string.Join(' ', new[] { value.X, value.Y, value.Z }.Select(Text));

    // Without a minus before a zero, which depends on the last digits.
    private static string Text(float value)
        => value.ToString(NumberFormat, CultureInfo.InvariantCulture) is var text && text == "-0.0" ? "0.0" : text;

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Vertex
    {
        public readonly Vector3 Position;
        public readonly uint Color;
    }

    private enum TargetKind
    {
        Object,
        GhostBlock
    }

    /// <summary>A camera that looks at the target from an angle.</summary>
    private sealed class View(float yaw, float pitch)
    {
        private readonly Vector3 _eye = RecordedGizmo.Start + (Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(yaw, pitch, 0.0f)) * 4000.0f);

        public float Yaw => yaw;

        public float Pitch => pitch;

        public Matrix4x4 Projection => Matrix4x4.CreateLookAt(_eye, RecordedGizmo.Start, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView(0.7f, 1.0f, 10.0f, 20000.0f);

        public Ray RayAt(float x, float y)
            => Ray.GetPickRay(new Vector2((x + 1.0f) * 500.0f, (1.0f - y) * 500.0f), Projection, 1000.0f, 1000.0f);
    }

    /// <summary>A gizmo that notes what it is asked to do, and does it.</summary>
    private sealed class RecordedGizmo : BaseGizmo
    {
        public static readonly Vector3 Start = new(3072.0f, -512.0f, 5120.0f);

        private Vector3 _position = Start;

        public TargetKind Kind { get; init; }
        public float Length { get; init; } = 768.0f;
        public bool IsUpsideDown { get; init; }
        public float AngleX { get; init; }
        public float AngleY { get; init; }
        public float AngleZ { get; init; }
        public Vector3 Sizes { get; init; } = Vector3.One;
        public bool HasRings { get; init; } = true;
        public Quaternion Turn { get; init; } = Quaternion.Identity;
        public bool FollowsTarget { get; init; }
        public bool ArrowsStay { get; init; }
        public Vector3 Moved => _position - Start;
        public Vector3 Scaled { get; private set; }
        public List<string> Calls { get; } = [];

        public void Reset()
        {
            _position = Start;
            Scaled = Vector3.Zero;
        }

        protected override Quaternion TargetRotation => Turn;
        protected override bool ArrowsFollowTarget => FollowsTarget && !ArrowsStay;
        protected override bool ScaleFollowsTarget => FollowsTarget;

        protected override Vector3 Position => _position;
        protected override Vector3 Scale => Sizes;
        protected override float RotationX => AngleX;
        protected override float RotationY => AngleY;
        protected override float RotationZ => AngleZ;
        protected override float Size => Length;
        protected override float CenterCubeSize => 128.0f;
        protected override float TranslationConeSize => 220.0f;
        protected override float ScaleCubeSize => 128.0f;
        protected override float LineThickness => 45.0f;
        protected override GizmoOrientation Orientation => IsUpsideDown ? GizmoOrientation.UpsideDown : GizmoOrientation.Normal;
        protected override bool SupportTranslateX => Kind == TargetKind.Object;
        protected override bool SupportTranslateY => true;
        protected override bool SupportTranslateZ => Kind == TargetKind.Object;
        protected override bool SupportScale => Kind == TargetKind.Object;
        protected override bool SupportRotationX => Kind == TargetKind.Object && HasRings;
        protected override bool SupportRotationY => Kind == TargetKind.Object && HasRings;
        protected override bool SupportRotationZ => Kind == TargetKind.Object && HasRings;

        protected override void GizmoMove(Vector3 newPos)
        {
            // The corner of a ghost block moves by the distance, and an object to the place.
            if (Kind == TargetKind.Object)
                _position = newPos;

            Calls.Add("to " + Text(newPos));
        }

        protected override void GizmoMoveDelta(Vector3 delta) => Calls.Add("by " + Text(delta));
        protected override void GizmoScaleX(float newScale) => NoteScale(Vector3.UnitX, newScale);
        protected override void GizmoScaleY(float newScale) => NoteScale(Vector3.UnitY, newScale);
        protected override void GizmoScaleZ(float newScale) => NoteScale(Vector3.UnitZ, newScale);

        private void NoteScale(Vector3 axis, float scale)
        {
            Scaled = axis * scale;
            Calls.Add("scale " + "XYZ"[(int)Vector3.Dot(axis, new Vector3(0.0f, 1.0f, 2.0f))] + " " + Text(scale * 10.0f));
        }

        protected override void GizmoRotateX(float newAngle) => Calls.Add("turn X " + Text(newAngle * 10.0f));
        protected override void GizmoRotateY(float newAngle) => Calls.Add("turn Y " + Text(newAngle * 10.0f));
        protected override void GizmoRotateZ(float newAngle) => Calls.Add("turn Z " + Text(newAngle * 10.0f));
    }
}
