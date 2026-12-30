#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Wad.ModelFiles;

namespace TombLib.Wad.Openings;

/// <summary>
/// Finds which parts of a door or a trapdoor move when it opens, and how, from its opening animation alone. It works for every model, and rather tells nothing than something wrong: it compares the
/// poses of the whole way, so a leaf that turns and shifts, a part that bends and a movement that can hardly be seen have no answer.
/// </summary>
public static class OpeningFinder
{
    // A door has two leaves at most. More parts that move in ways of their own, as in a curtain, have no hinge that one line could show.
    private const int MaxLeaves = 2;

    // Smaller turns and shifts are the rattling of a lock.
    private const float LeastTurn = 20.0f;
    private const float LeastShift = 64.0f;

    // A leaf that shifts may not turn by more degrees than this.
    private const float MostTurnOfShift = 3.0f;

    // How far a leaf may stray from its hinge or its straight line, as a part of its size, and at least in units.
    private const float StrayPart = 0.08f;
    private const float LeastStray = 16.0f;

    /// <summary>Finds the leaves of a model that opens.</summary>
    /// <param name="moveable">The model. While it is closed it has the first pose of its first animation, which is how every game places it and how the editor shows it.</param>
    /// <param name="openStates">The states that the game can ask for to open the model. When the model knows more than one of them, all have to open it in the same way.</param>
    /// <returns>The leaves, or none when the way it opens is not certain.</returns>
    public static IReadOnlyList<OpeningLeaf> Find(WadMoveable moveable, IReadOnlyList<ushort> openStates)
    {
        IReadOnlyList<OpeningLeaf>? found = null;

        foreach (ushort state in openStates)
        {
            if (GetWay(moveable, state) is not { Count: > 1 } way)
                continue;

            var leaves = FindLeaves(moveable, way);

            if (leaves.Count == 0 || (found is not null && !AreAlike(found, leaves)))
                return [];

            found ??= leaves;
        }

        return found ?? [];
    }

    /// <summary>Finds the leaves of a model that the game does not ask for a state. It opens as soon as it is active, with its first animation and those that follow it.</summary>
    /// <param name="moveable">The model.</param>
    /// <returns>The leaves, or none when the way it opens is not certain.</returns>
    public static IReadOnlyList<OpeningLeaf> FindOfFirstAnimation(WadMoveable moveable)
        => moveable.Animations is [{ KeyFrames.Count: > 0 } first, ..] && Follow(moveable, first.KeyFrames[0], 0, 0) is { Count: > 1 } way ? FindLeaves(moveable, way) : [];

    // The poses from closed to open: the first pose of the model, and what a change of the state leads through.
    private static List<WadKeyFrame> GetWay(WadMoveable moveable, ushort state)
    {
        if (moveable.Animations is not [{ KeyFrames.Count: > 0 } closed, ..] || closed.StateId == state)
            return [];

        if (closed.StateChanges.Find(change => change.StateId == state)?.Dispatches is not [var dispatch, ..])
            return [];

        return dispatch.NextAnimation == 0 ? [] : Follow(moveable, closed.KeyFrames[0], dispatch.NextAnimation, dispatch.NextLowFrame);
    }

    // A pose and the key frames of an animation and those that follow it, until one repeats itself.
    private static List<WadKeyFrame> Follow(WadMoveable moveable, WadKeyFrame closed, int next, int nextFrame)
    {
        List<WadKeyFrame> way = [closed];

        // The first animation shows the closed model. When it comes again, the model has closed itself.
        HashSet<int> visited = [0];

        if (next == 0)
            visited.Clear();

        while (next < moveable.Animations.Count && visited.Add(next))
        {
            var animation = moveable.Animations[next];
            bool isLast = animation.NextAnimation == next || visited.Contains(animation.NextAnimation);
            bool isPose = isLast && way.Count > 1;
            int frameRate = Math.Max((int)animation.FrameRate, 1);
            int first = Math.Min(nextFrame / frameRate, Math.Max(animation.KeyFrames.Count - 1, 0));

            // The game goes on after the end frame, whatever key frames there are behind it.
            int last = (animation.EndFrame + frameRate - 1) / frameRate;

            // What repeats itself at the end is the open model, which can go on swinging.
            way.AddRange(animation.KeyFrames.Skip(first).Take(isPose ? 1 : Math.Max(last - first, 0) + 1));

            next = animation.NextAnimation;
            nextFrame = animation.NextFrame;
        }

        return way.TrueForAll(keyFrame => keyFrame.Angles.Count >= moveable.Bones.Count) ? way : [];
    }

    private static IReadOnlyList<OpeningLeaf> FindLeaves(WadMoveable moveable, IReadOnlyList<WadKeyFrame> way)
    {
        IReadOnlyList<Matrix4x4>[] poses = [.. way.Select(keyFrame => MoveableSceneBuilder.GetTransforms(moveable, keyFrame))];
        List<MovingPart> parts = [];

        for (int i = 0; i < moveable.Bones.Count; i++)
        {
            if (moveable.Bones[i].Mesh is not { VertexPositions.Count: > 0 } mesh)
                continue;

            var part = new MovingPart([.. mesh.VertexPositions.Select(position => Vector3.Transform(position, poses[0][i]))], [.. poses.Skip(1).Select(pose => RigidMotion.Between(poses[0][i], pose[i]))]);

            if (part.LargestMove >= LeastShift)
                parts.Add(part);
        }

        // The largest part leads a leaf, and what goes the same way, such as its handle, belongs to it.
        parts.Sort(static (first, second) => second.Size.CompareTo(first.Size));

        List<OpeningLeaf> leaves = [];

        while (parts.Count > 0)
        {
            var leader = parts[0];
            float stray = GetStray(leader.Size);
            Vector3[] points = [.. parts.Where(part => part.GoesWith(leader, stray)).SelectMany(static part => part.Points)];

            if (leaves.Count == MaxLeaves || TryCreateLeaf(points, leader.Way) is not { } leaf)
                return [];

            leaves.Add(leaf);
            parts.RemoveAll(part => part.GoesWith(leader, stray));
        }

        // One leaf that turns and another one that shifts are no door that one kind of mark explains.
        return leaves.TrueForAll(leaf => leaf.Hinge.HasValue == leaves[0].Hinge.HasValue) ? leaves : [];
    }

    private static OpeningLeaf? TryCreateLeaf(IReadOnlyList<Vector3> points, IReadOnlyList<RigidMotion> way)
    {
        var closed = BoundsOf(points);
        var end = way[^1];
        float stray = GetStray(closed.Size.Length());

        if (end.Angle >= LeastTurn)
        {
            return HingeEdgeFinder.Find(points, end.GetPointOnAxis(closed.Center), end.Axis, stray) is { } hinge && way.All(motion => KeepsHinge(motion, hinge, stray))
                ? new OpeningLeaf(closed, hinge.Edge, null)
                : null;
        }

        var shift = end.Move(closed.Center);

        return shift.Length() >= LeastShift && way.All(motion => IsOnTheWay(motion, closed.Center, shift, stray)) ? new OpeningLeaf(closed, null, Vector3.Normalize(shift)) : null;
    }

    // A leaf turns about its hinge alone if both ends of the hinge stay where they are all the time.
    private static bool KeepsHinge(RigidMotion motion, HingeLine hinge, float stray)
        => motion.Move(hinge.Start).Length() <= stray && motion.Move(hinge.End).Length() <= stray;

    private static bool IsOnTheWay(RigidMotion motion, Vector3 center, Vector3 shift, float stray)
    {
        var move = motion.Move(center);
        float along = Vector3.Dot(move, shift) / shift.Length();
        float aside = (move - (Vector3.Normalize(shift) * along)).Length();

        return motion.Angle <= MostTurnOfShift && aside <= stray && along >= -stray;
    }

    private static bool AreAlike(IReadOnlyList<OpeningLeaf> first, IReadOnlyList<OpeningLeaf> second)
        => first.Count == second.Count && first.Zip(second).All(static pair => IsAlike(pair.First, pair.Second));

    private static bool IsAlike(OpeningLeaf first, OpeningLeaf second)
    {
        if (first.Hinge is { } hinge && second.Hinge is { } other)
        {
            float stray = GetStray(first.Closed.Size.Length());
            float straight = MathF.Max(Vector3.Distance(hinge.Start, other.Start), Vector3.Distance(hinge.End, other.End));
            float crossed = MathF.Max(Vector3.Distance(hinge.Start, other.End), Vector3.Distance(hinge.End, other.Start));

            return MathF.Min(straight, crossed) <= stray;
        }

        return first.Direction is { } direction && second.Direction is { } otherDirection && Vector3.Dot(direction, otherDirection) > 0.99f;
    }

    private static float GetStray(float size)
        => MathF.Max(LeastStray, size * StrayPart);

    private static BoundingBox BoundsOf(IEnumerable<Vector3> points)
        => points.Aggregate(new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.MinValue)), static (box, point) => box.Union(new BoundingBox(point, point)));

    // A bone that moves: the points of its mesh while the model is closed, and what each later pose does to them.
    private sealed class MovingPart(IReadOnlyList<Vector3> points, IReadOnlyList<RigidMotion> way)
    {
        private readonly BoundingBox _box = BoundsOf(points);

        public IReadOnlyList<Vector3> Points => points;

        public IReadOnlyList<RigidMotion> Way => way;

        public float Size { get; } = BoundsOf(points).Size.Length();

        public float LargestMove { get; } = way.Max(motion => points.Max(point => motion.Move(point).Length()));

        public bool GoesWith(MovingPart leader, float stray)
        {
            Vector3[] corners = [_box.Minimum, _box.Maximum, _box.Center];
            return Way.Zip(leader.Way).All(pair => pair.First.DistanceTo(pair.Second, corners) <= stray);
        }
    }
}
