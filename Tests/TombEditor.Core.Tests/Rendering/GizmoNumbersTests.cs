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
        public List<string> Calls { get; } = [];

        public void Reset()
            => _position = Start;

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
        protected override bool SupportRotationX => Kind == TargetKind.Object;
        protected override bool SupportRotationY => Kind == TargetKind.Object;
        protected override bool SupportRotationZ => Kind == TargetKind.Object;

        protected override void GizmoMove(Vector3 newPos)
        {
            // The corner of a ghost block moves by the distance, and an object to the place.
            if (Kind == TargetKind.Object)
                _position = newPos;

            Calls.Add("to " + Text(newPos));
        }

        protected override void GizmoMoveDelta(Vector3 delta) => Calls.Add("by " + Text(delta));
        protected override void GizmoScaleX(float newScale) => Calls.Add("scale X " + Text(newScale * 10.0f));
        protected override void GizmoScaleY(float newScale) => Calls.Add("scale Y " + Text(newScale * 10.0f));
        protected override void GizmoScaleZ(float newScale) => Calls.Add("scale Z " + Text(newScale * 10.0f));
        protected override void GizmoRotateX(float newAngle) => Calls.Add("turn X " + Text(newAngle * 10.0f));
        protected override void GizmoRotateY(float newAngle) => Calls.Add("turn Y " + Text(newAngle * 10.0f));
        protected override void GizmoRotateZ(float newAngle) => Calls.Add("turn Z " + Text(newAngle * 10.0f));
    }
}
