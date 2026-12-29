using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using TestSupport;
using TombLib;
using TombLib.Graphics;
using TombLib.Rendering.Preview;

namespace TombEditor.Tests.Rendering;

/// <summary>The gizmo that keeps its size on the screen: the pointer takes the handle that is seen there, and every handle can be taken.</summary>
[TestClass]
public sealed class GizmoPickingTests
{
    private const int Width = 900;
    private const int Height = 700;
    private const float Distance = 9000.0f;

    // How far around a pixel the same handle has to be seen: at an outline the drawing and the picking can round to different sides.
    private const int Margin = 2;

    private static readonly Vector3 s_middle = new(5000.0f, 600.0f, -3000.0f);

    private static readonly GizmoMode[] s_solid =
    [
        GizmoMode.TranslateX, GizmoMode.TranslateY, GizmoMode.TranslateZ, GizmoMode.ScaleX, GizmoMode.ScaleY, GizmoMode.ScaleZ,
        .. Enumerable.Range(0, GizmoBox.HandleCount).Select(GizmoBox.GetMode)
    ];

    private static readonly GizmoMode[] s_rings = [GizmoMode.RotateX, GizmoMode.RotateY, GizmoMode.RotateZ];

    /// <summary>
    /// Compares what is drawn with what is taken, from views at random and from some where handles stand behind each other. A volume of 0.05 is smaller than the gizmo, the sides of 0.35 are near the
    /// tips of the arrows, and 3 has the viewer inside.
    /// </summary>
    [TestMethod]
    [DataRow(0.0f)]
    [DataRow(0.05f)]
    [DataRow(0.2f)]
    [DataRow(0.35f)]
    [DataRow(3.0f)]
    public void WhatIsSeenIsTaken(float share)
    {
        var random = new Random(3);
        (float Pitch, float Yaw)[] views =
        [
            (1.45f, 0.0f), (0.0f, 0.0f), (0.0f, MathF.PI / 2.0f), (0.15f, 1.35f),
            .. Enumerable.Range(0, 6).Select(_ => ((random.NextSingle() * 2.6f) - 1.3f, random.NextSingle() * MathF.Tau))
        ];

        foreach ((float pitch, float yaw) in views)
        {
            var gizmo = new ScreenGizmo(pitch, yaw) { Box = share > 0.0f ? new Vector3(Distance * share) : null, Turn = Quaternion.CreateFromYawPitchRoll(yaw * 0.3f, 0.0f, 0.0f) };
            GizmoMode[,] seen = gizmo.GetSeen();
            int compared = 0;

            for (int y = Margin; y < Height - Margin; y += 2)
            {
                for (int x = Margin; x < Width - Margin; x += 2)
                {
                    GizmoMode expected = seen[x, y];

                    if (expected == GizmoMode.None || !IsClear(seen, x, y))
                        continue;

                    GizmoMode taken = gizmo.PickAt(new Vector2(x + 0.5f, y + 0.5f));
                    compared++;

                    Assert.IsTrue(taken == expected || (s_rings.Contains(expected) && (s_rings.Contains(taken) || gizmo.IsFromTheEdge(expected))), $"Pitch {pitch}, yaw {yaw}, pixel {x} {y}: {expected} is seen, {taken} is taken.");
                }
            }

            Assert.IsTrue(compared > 500, $"{compared} pixels");
        }
    }

    /// <summary>From the usual views no handle of a volume hides another one so far that it could not be taken, also when a side comes near the tip of an arrow.</summary>
    [TestMethod]
    public void NoHandleOfAVolumeIsLost()
    {
        foreach (float half in new[] { 5.0f, 60.0f, 130.0f, 140.0f, 148.0f, 160.0f, 190.0f, 203.0f, 206.0f, 260.0f })
        {
            for (int view = 0; view < 12; view++)
            {
                float pitch = 0.2f + (view % 3 * 0.35f);
                var gizmo = new ScreenGizmo(pitch, (view * 0.52f) + 0.07f);

                // Half of the volume in pixels.
                gizmo.Box = new Vector3(gizmo.State.Size * 2.0f * half / 153.6f);

                foreach (GizmoMode handle in s_solid.Where(static mode => mode is < GizmoMode.ScaleX or >= GizmoMode.FirstBoxHandle))
                {
                    int area = gizmo.CountTaken(handle);
                    Assert.IsTrue(area >= 50, $"Half a side of {half} pixels, view {view}: {handle} can be taken at {area} pixels.");
                }
            }
        }
    }

    /// <summary>A gizmo with every kind of handle has more vertices than the first buffer holds.</summary>
    [TestMethod]
    public void TheBufferGrowsWithTheGizmo()
    {
        var gizmo = new ScreenGizmo(0.5f, 0.6f) { Box = new Vector3(Distance * 0.05f), IsFixed = true };
        var device = new RecordingDevice();
        using var renderer = new GizmoRenderer(device);

        gizmo.Hold(GizmoMode.RotateY);
        renderer.Render(device, gizmo.State, gizmo.ViewProjection);

        ReadOnlySpan<Vertex> vertices = MemoryMarshal.Cast<byte, Vertex>(device.Written("GizmoVertices"));

        Assert.IsTrue(vertices.Length > 8192, $"{vertices.Length} vertices");
        Assert.AreEqual(0xFFFFFFFFu, vertices[^1].Color, "The line to the pointer is the last one.");
    }

    private static bool IsClear(GizmoMode[,] seen, int x, int y)
    {
        bool isRing = s_rings.Contains(seen[x, y]);

        for (int i = x - Margin; i <= x + Margin; i++)
        {
            for (int j = y - Margin; j <= y + Margin; j++)
            {
                // A ring is only a thin line.
                if (seen[i, j] != seen[x, y] && !(isRing && (seen[i, j] == GizmoMode.None || s_rings.Contains(seen[i, j]) || IsSquare(seen[i, j]))))
                    return false;
            }
        }

        return true;
    }

    private static bool IsSquare(GizmoMode mode) => mode >= GizmoMode.FirstBoxHandle;

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Vertex(Vector3 Position, uint Color);

    private sealed class ScreenGizmo(float pitch, float yaw) : BaseGizmo
    {
        private readonly ArcBallCamera _camera = new(s_middle, pitch, yaw, -1.5f, 1.5f, Distance, -1000000.0f, 1000000.0f, 50.0f * MathF.PI / 180.0f);

        public Vector3? Box { get; set; }
        public Quaternion Turn { get; init; } = Quaternion.Identity;
        public bool IsFixed { get; init; }
        public PublicState State => GetPublicState();
        public Matrix4x4 ViewProjection => _camera.GetViewProjectionMatrix(Width, Height);

        protected override GizmoView? View => IsFixed ? null : new GizmoView(ViewProjection, _camera.GetPosition(), new Vector2(Width, Height), 1.0f);
        protected override Vector3 Position => s_middle;
        protected override Vector3 Scale => Vector3.One;
        protected override Vector3? BoxSize => Box;
        protected override Quaternion TargetRotation => Turn;
        protected override float RotationX => 0.0f;
        protected override float RotationY => 0.0f;
        protected override float RotationZ => 0.0f;
        protected override float Size => 1536.0f;
        protected override float CenterCubeSize => 128.0f;
        protected override float TranslationConeSize => 220.0f;
        protected override float ScaleCubeSize => 128.0f;
        protected override float LineThickness => 45.0f;
        protected override GizmoOrientation Orientation => GizmoOrientation.Normal;
        protected override bool SupportTranslateX => true;
        protected override bool SupportTranslateY => true;
        protected override bool SupportTranslateZ => true;
        protected override bool SupportScale => Box is null || IsFixed;
        protected override bool SupportRotationX => true;
        protected override bool SupportRotationY => true;
        protected override bool SupportRotationZ => true;

        /// <summary>Starts a drag without a pointer.</summary>
        public void Hold(GizmoMode handle)
            => ActivateGizmo((PickingResultGizmo)Activator.CreateInstance(typeof(PickingResultGizmo), BindingFlags.Instance | BindingFlags.NonPublic, null, [handle], null)!);

        public GizmoMode PickAt(Vector2 place)
        {
            _ = GizmoUpdateHoverEffect(DoPicking(Ray.GetPickRay(place, ViewProjection, Width, Height)));
            GizmoMode mode = State.HoveredMode;
            ResetInteraction();

            return mode;
        }

        /// <summary>Tells whether a ring is seen from its edge, where a pixel has no clear place on it.</summary>
        public bool IsFromTheEdge(GizmoMode ring)
        {
            Vector3 toEye = Vector3.Normalize(_camera.GetPosition() - s_middle);

            return Math.Abs(ring switch { GizmoMode.RotateX => toEye.X, GizmoMode.RotateY => toEye.Y, _ => toEye.Z }) < 0.05f;
        }

        /// <summary>Counts the pixels where the pointer takes a handle.</summary>
        public int CountTaken(GizmoMode handle)
        {
            Vector2 middle = GetPixel(GetPlace(handle));
            int count = 0;

            for (int y = -21; y <= 21; y += 3)
            {
                for (int x = -21; x <= 21; x += 3)
                    count += PickAt(middle + new Vector2(x, y)) == handle ? 9 : 0;
            }

            return count;
        }

        /// <summary>Gets the handle that is seen at each pixel: the nearest solid one, below them the rings, and below those the faint squares. The shafts of the arrows are no handles.</summary>
        public GizmoMode[,] GetSeen()
        {
            var seen = new GizmoMode[Width, Height];
            var depth = new float[Width, Height];
            GizmoBox? box = State.Box;
            bool IsFaint(GizmoMode mode) => box is { } sides && IsSquare(mode) && sides.IsFar(mode - GizmoMode.FirstBoxHandle);

            foreach (GizmoMode[] layer in new[] { s_solid.Where(IsFaint).ToArray(), s_rings, s_solid.Where(mode => !IsFaint(mode)).ToArray() })
            {
                Array.Clear(depth);

                foreach (GizmoMode handle in layer.Where(mode => IsSquare(mode) ? box is not null : mode is < GizmoMode.ScaleX or > GizmoMode.ScaleZ || SupportScale))
                    Draw(handle, seen, depth);
            }

            return seen;
        }

        // While a handle is dragged no other one is drawn.
        private void Draw(GizmoMode handle, GizmoMode[,] seen, float[,] depth)
        {
            var device = new RecordingDevice();
            using var renderer = new GizmoRenderer(device);

            Hold(handle);
            renderer.Render(device, State, ViewProjection);
            ResetInteraction();

            ReadOnlySpan<Vertex> vertices = MemoryMarshal.Cast<byte, Vertex>(device.Written("GizmoVertices"));
            bool isRing = s_rings.Contains(handle);
            Vector3 place = isRing ? s_middle : GetPlace(handle);

            // The shaft and the stem reach further away than the handle itself, and the sector of a ring is not solid.
            float reach = IsSquare(handle) ? State.Box!.Value.GetSquare(handle - GizmoMode.FirstBoxHandle).Length() * 1.01f : State.TranslationConeSize * 0.9f;

            for (int i = 0; i + 2 < vertices.Length; i += 3)
            {
                Vertex a = vertices[i], b = vertices[i + 1], c = vertices[i + 2];

                if (isRing ? a.Color >> 24 == 0xFF && i + 5 < vertices.Length : IsNear(a) && IsNear(b) && IsNear(c))
                    Fill(handle, ToScreen(a.Position), ToScreen(b.Position), ToScreen(c.Position), seen, depth);
            }

            bool IsNear(Vertex vertex) => Vector3.Distance(vertex.Position, place) <= reach;
        }

        // The depth is 1 / W, which is linear on the screen; the largest one is the nearest.
        private static void Fill(GizmoMode handle, Vector3 a, Vector3 b, Vector3 c, GizmoMode[,] seen, float[,] depth)
        {
            float area = Cross(b - a, c - a);

            if (area == 0.0f || Math.Min(a.Z, Math.Min(b.Z, c.Z)) <= 0.0f)
                return;

            Vector3 low = Vector3.Max(Vector3.Min(a, Vector3.Min(b, c)), Vector3.Zero);
            Vector3 high = Vector3.Min(Vector3.Max(a, Vector3.Max(b, c)), new Vector3(Width - 1, Height - 1, 1.0f));

            for (int y = (int)low.Y; y <= (int)high.Y; y++)
            {
                for (int x = (int)low.X; x <= (int)high.X; x++)
                {
                    var pixel = new Vector3(x + 0.5f, y + 0.5f, 0.0f);
                    float u = Cross(b - pixel, c - pixel) / area;
                    float v = Cross(c - pixel, a - pixel) / area;
                    float w = 1.0f - u - v;
                    float near = (u * a.Z) + (v * b.Z) + (w * c.Z);

                    if (u < 0.0f || v < 0.0f || w < 0.0f || near <= depth[x, y])
                        continue;

                    depth[x, y] = near;
                    seen[x, y] = handle;
                }
            }
        }

        private static float Cross(Vector3 a, Vector3 b) => (a.X * b.Y) - (a.Y * b.X);

        private Vector3 GetPlace(GizmoMode handle)
        {
            PublicState state = State;

            if (IsSquare(handle))
                return s_middle + state.Box!.Value.GetHandle(handle - GizmoMode.FirstBoxHandle);

            Vector3 axis = handle switch
            {
                GizmoMode.TranslateX or GizmoMode.ScaleX => Vector3.UnitX,
                GizmoMode.TranslateY or GizmoMode.ScaleY => Vector3.UnitY,
                _ => -Vector3.UnitZ
            };

            if (handle is GizmoMode.ScaleX or GizmoMode.ScaleY or GizmoMode.ScaleZ)
                return s_middle + (axis * state.Size * 0.5f);

            var arrow = new GizmoArrow(s_middle, axis, state.Size, state.TranslationConeSize);
            return (arrow.BaseCenter + arrow.Apex) * 0.5f;
        }

        private Vector2 GetPixel(Vector3 position)
        {
            Vector3 place = ToScreen(position);
            return new Vector2(place.X, place.Y);
        }

        private Vector3 ToScreen(Vector3 position)
        {
            Vector4 clip = Vector4.Transform(position, ViewProjection);

            // Behind the viewer nothing is drawn.
            return clip.W < 1.0f ? new Vector3(0.0f, 0.0f, -1.0f) : new Vector3(((clip.X / clip.W) + 1.0f) * Width * 0.5f, (1.0f - (clip.Y / clip.W)) * Height * 0.5f, 1.0f / clip.W);
        }

        protected override void GizmoMove(Vector3 newPos) { }
        protected override void GizmoMoveDelta(Vector3 delta) { }
        protected override void GizmoScaleX(float newScale) { }
        protected override void GizmoScaleY(float newScale) { }
        protected override void GizmoScaleZ(float newScale) { }
        protected override void GizmoRotateX(float newAngle) { }
        protected override void GizmoRotateY(float newAngle) { }
        protected override void GizmoRotateZ(float newAngle) { }
    }
}
