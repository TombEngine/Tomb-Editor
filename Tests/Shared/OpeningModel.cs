using System.Numerics;
using TombLib;
using TombLib.Utils;
using TombLib.Wad;

namespace TestSupport;

/// <summary>A part of a model that opens: a box with a joint of its own, on the first bone or on another part.</summary>
/// <param name="Closed">The box while the model is closed, in the space of the model.</param>
/// <param name="Joint">The point that the part turns about.</param>
/// <param name="Turns">The rotation of each key frame of the opening animation, in degrees about X, Y and Z.</param>
/// <param name="OnPartBefore">Whether the part hangs on the part before it instead of the first bone.</param>
internal sealed record OpeningPart(BoundingBox Closed, Vector3 Joint, IReadOnlyList<Vector3> Turns, bool OnPartBefore = false);

/// <summary>Makes balls, and doors and trapdoors of boxes with a closed animation, an opening animation and an open one, as the wads of the games have them.</summary>
internal static class OpeningModel
{
    /// <summary>The state of a closed model.</summary>
    public const ushort Closed = 0;

    /// <summary>The state of an open model.</summary>
    public const ushort Open = 1;

    /// <summary>The leaf of a door that fills one side of a sector, 64 units thick.</summary>
    public static BoundingBox Leaf { get; } = new(new Vector3(-512, 0, 448), new Vector3(512, 1024, 512));

    /// <summary>The leaf of a trapdoor that fills a sector, 32 units thick.</summary>
    public static BoundingBox Lid { get; } = new(new Vector3(-512, -32, -512), new Vector3(512, 0, 512));

    /// <summary>Gives a turn of a part, from nothing to all of it.</summary>
    /// <param name="end">The rotation at the end, in degrees about X, Y and Z.</param>
    /// <param name="keyFrames">How many key frames there are.</param>
    /// <returns>The rotation of each key frame.</returns>
    public static IReadOnlyList<Vector3> TurnTo(Vector3 end, int keyFrames = 4)
        => [.. Enumerable.Range(0, keyFrames).Select(i => end * i / Math.Max(keyFrames - 1, 1))];

    /// <summary>Makes a door of one leaf that turns.</summary>
    /// <param name="id">The slot.</param>
    /// <param name="onRight">Whether its hinge is on the side of positive X instead of negative X.</param>
    /// <param name="degrees">The angle that it turns by.</param>
    /// <returns>The model.</returns>
    public static WadMoveable CreateHinged(uint id, bool onRight = false, float degrees = 90.0f)
        => Create(id, [new OpeningPart(Leaf, new Vector3(onRight ? 512 : -512, 0, 480), TurnTo(new Vector3(0, degrees, 0)))]);

    /// <summary>Makes a door of two leaves that turn about the outer edges.</summary>
    /// <param name="id">The slot.</param>
    /// <returns>The model.</returns>
    public static WadMoveable CreateDouble(uint id) => Create(id,
    [
        new OpeningPart(new BoundingBox(new Vector3(-512, 0, 448), new Vector3(0, 1024, 512)), new Vector3(-512, 0, 480), TurnTo(new Vector3(0, 90, 0))),
        new OpeningPart(new BoundingBox(new Vector3(0, 0, 448), new Vector3(512, 1024, 512)), new Vector3(512, 0, 480), TurnTo(new Vector3(0, -90, 0)))
    ]);

    /// <summary>Makes a trapdoor that falls open about its edge at positive Z.</summary>
    /// <param name="id">The slot.</param>
    /// <returns>The model.</returns>
    public static WadMoveable CreateTrapdoor(uint id)
        => Create(id, [new OpeningPart(Lid, new Vector3(0, -16, 512), TurnTo(new Vector3(-90, 0, 0)))]);

    /// <summary>Makes a door of one leaf that moves straight.</summary>
    /// <param name="id">The slot.</param>
    /// <param name="shift">The way that it moves.</param>
    /// <returns>The model.</returns>
    public static WadMoveable CreateSliding(uint id, Vector3 shift)
        => Create(id, [new OpeningPart(Leaf, new Vector3(0, 512, 480), TurnTo(Vector3.Zero))], TurnTo(shift));

    /// <summary>Makes a ball that lies on the point where it is placed.</summary>
    /// <param name="id">The slot.</param>
    /// <param name="radius">Its radius.</param>
    /// <returns>The model.</returns>
    public static WadMoveable CreateBall(uint id, float radius)
    {
        var moveable = new WadMoveable(new WadMoveableId(id));
        moveable.Bones.Add(new WadBone { Name = "Ball", OpCode = WadLinkOpcode.NotUseStack, Mesh = CreateSphere(radius) });
        moveable.Animations.Add(CreateAnimation("Ball", Closed, 0, [CreateKeyFrame([], 0, Vector3.Zero)]));

        return moveable;
    }

    /// <summary>Makes a model of boxes. The first bone has no mesh.</summary>
    /// <param name="id">The slot.</param>
    /// <param name="parts">The parts.</param>
    /// <param name="offsets">Where the first bone is in each key frame of the opening animation; <see langword="null"/> while it stands still.</param>
    /// <param name="openState">The state of the open model.</param>
    /// <returns>The model.</returns>
    public static WadMoveable Create(uint id, IReadOnlyList<OpeningPart> parts, IReadOnlyList<Vector3>? offsets = null, ushort openState = Open)
    {
        var moveable = new WadMoveable(new WadMoveableId(id));
        moveable.Bones.Add(new WadBone { Name = "Root", OpCode = WadLinkOpcode.NotUseStack, Mesh = new WadMesh { Name = "Root" } });

        for (int i = 0; i < parts.Count; i++)
        {
            var part = parts[i];

            moveable.Bones.Add(new WadBone
            {
                Name = "Part" + i,
                OpCode = i == 0 ? WadLinkOpcode.Push : part.OnPartBefore ? WadLinkOpcode.NotUseStack : WadLinkOpcode.Read,
                Translation = part.Joint - (part.OnPartBefore ? parts[i - 1].Joint : Vector3.Zero),
                Mesh = CreateBox("Part" + i, part.Closed.Minimum - part.Joint, part.Closed.Maximum - part.Joint)
            });
        }

        int keyFrames = parts.Max(static part => part.Turns.Count);
        WadKeyFrame[] opening = [.. Enumerable.Range(0, keyFrames).Select(i => CreateKeyFrame(parts, i, offsets?[i] ?? Vector3.Zero))];

        var closed = CreateAnimation("Closed", Closed, 0, opening[..1]);
        closed.StateChanges.Add(new WadStateChange { StateId = openState, Dispatches = { new WadAnimDispatch(0, 1, 1, 0) } });

        moveable.Animations.Add(closed);
        moveable.Animations.Add(CreateAnimation("Opening", openState, 2, opening));
        moveable.Animations.Add(CreateAnimation("Open", openState, 2, opening[^1..]));

        return moveable;
    }

    /// <summary>Makes an animation of one frame for each key frame.</summary>
    /// <param name="name">The name.</param>
    /// <param name="state">The state.</param>
    /// <param name="next">The number of the animation that follows.</param>
    /// <param name="keyFrames">The key frames.</param>
    /// <returns>The animation.</returns>
    public static WadAnimation CreateAnimation(string name, ushort state, ushort next, IReadOnlyList<WadKeyFrame> keyFrames)
    {
        var animation = new WadAnimation { Name = name, StateId = state, NextAnimation = next, FrameRate = 1, EndFrame = (ushort)(keyFrames.Count - 1) };
        animation.KeyFrames.AddRange(keyFrames.Select(static keyFrame => keyFrame.Clone()));

        return animation;
    }

    private static WadKeyFrame CreateKeyFrame(IReadOnlyList<OpeningPart> parts, int index, Vector3 offset)
    {
        var keyFrame = new WadKeyFrame { Offset = offset };
        keyFrame.Angles.Add(new WadKeyFrameRotation());
        keyFrame.Angles.AddRange(parts.Select(part => new WadKeyFrameRotation { Rotations = part.Turns[Math.Min(index, part.Turns.Count - 1)] }));

        return keyFrame;
    }

    private static WadMesh CreateBox(string name, Vector3 low, Vector3 high)
    {
        var mesh = new WadMesh { Name = name };

        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? low.X : high.X, (i & 2) == 0 ? low.Y : high.Y, (i & 4) == 0 ? low.Z : high.Z);
            mesh.VertexPositions.Add(corner);
            mesh.VertexNormals.Add(Vector3.Normalize(corner - ((low + high) * 0.5f)));
            mesh.VertexColors.Add(new Vector3(0.5f));
        }

        // The corners of each side, clockwise as seen from outside.
        foreach (int[] side in (int[][])[[0, 2, 3, 1], [5, 7, 6, 4], [4, 6, 2, 0], [1, 3, 7, 5], [2, 6, 7, 3], [4, 0, 1, 5]])
            AddQuad(mesh, side);

        mesh.BoundingBox = new BoundingBox(low, high);
        mesh.BoundingSphere = new BoundingSphere((low + high) * 0.5f, Vector3.Distance(low, high) * 0.5f);

        return mesh;
    }

    private static WadMesh CreateSphere(float radius)
    {
        const int Rings = 8;
        const int Sides = 16;

        var mesh = new WadMesh { Name = "Ball" };
        var middle = new Vector3(0, radius, 0);

        for (int ring = 0; ring <= Rings; ring++)
        {
            (float height, float width) = (-MathF.Cos(MathF.PI * ring / Rings), MathF.Sin(MathF.PI * ring / Rings));

            for (int side = 0; side < Sides; side++)
            {
                (float z, float x) = MathF.SinCos(MathF.Tau * side / Sides);
                var normal = new Vector3(x * width, height, z * width);
                mesh.VertexPositions.Add(middle + (normal * radius));
                mesh.VertexNormals.Add(normal);
                mesh.VertexColors.Add(new Vector3(0.5f));
            }
        }

        for (int ring = 0; ring < Rings; ring++)
        {
            for (int side = 0; side < Sides; side++)
            {
                int next = (side + 1) % Sides;
                AddQuad(mesh, [(ring * Sides) + side, ((ring + 1) * Sides) + side, ((ring + 1) * Sides) + next, (ring * Sides) + next]);
            }
        }

        mesh.BoundingBox = new BoundingBox(middle - new Vector3(radius), middle + new Vector3(radius));
        mesh.BoundingSphere = new BoundingSphere(middle, radius);

        return mesh;
    }

    private static void AddQuad(WadMesh mesh, ReadOnlySpan<int> corners) => mesh.Polys.Add(new WadPolygon
    {
        Shape = WadPolygonShape.Quad,
        Index0 = corners[0],
        Index1 = corners[1],
        Index2 = corners[2],
        Index3 = corners[3],
        Texture = new TextureArea { Texture = s_texture.Value, TexCoord0 = new Vector2(0, 0), TexCoord1 = new Vector2(0, 32), TexCoord2 = new Vector2(32, 32), TexCoord3 = new Vector2(32, 0), DoubleSided = true }
    });

    private static readonly Lazy<WadTexture> s_texture = new(static () =>
    {
        var image = ImageC.CreateNew(32, 32);

        // Planks, so the pictures show which way a leaf stands.
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                byte shade = x % 8 == 0 ? (byte)70 : (byte)(130 + ((x / 8) * 6));
                image.SetPixel(x, y, new ColorC(shade, (byte)(shade * 3 / 4), (byte)(shade / 2)));
            }
        }

        return new WadTexture(image);
    });
}
