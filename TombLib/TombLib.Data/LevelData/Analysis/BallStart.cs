#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// Tells which way a ball that rolls where the floor leads it starts, by the rule of its control routine. The ball compares the floor below its middle with the floor on its four sides, along X
/// and along Z, and half of each difference adds to its speed. So it goes down the exact tilt of the floor, unlike Lara, who slides along one of the axes (<see cref="SlideDirections"/>).
/// </summary>
/// <remarks>
/// A side that is more than a click lower adds nothing, and a side that is more than a click higher, or a wall near it, stops the ball. Tomb Engine looks at the ceiling as well. The turn of the
/// object has no effect. The answer is only about the start: the way of the ball can bend later. Bridges and other objects that the ball lies on are not looked at.
/// </remarks>
public static class BallStart
{
    private const float NearProbe = Level.SectorSizeUnit / 8.0f;
    private const float Click = Level.FullClickHeight;

    // Tomb Engine takes the middle of a ball to be 511 units above the floor and below the ceiling.
    private const float Diameter = 1022.0f;

    // The engine has whole numbers, so a smaller push is none.
    private const float LeastPush = 1.0f;

    // The least height of a step between the halves of a sector that counts.
    private const float LeastStep = 16.0f;

    // Half of a unit is beside a diagonal and still on the same side of everything else.
    private const float Beside = 0.5f;

    /// <summary>Finds the direction in which a ball starts.</summary>
    /// <param name="space">The rooms, with the flip maps that are on.</param>
    /// <param name="room">The room of the ball.</param>
    /// <param name="position">The position of the ball in its room. A ball above the floor falls first, so its height has no effect.</param>
    /// <param name="rules">What the ball looks at.</param>
    /// <returns>The direction in X and Z with a length of 1, or <see langword="null"/> when the ball stays or when its start is not certain.</returns>
    public static Vector2? Find(LevelSpace space, Room room, Vector3 position, FloorBalls rules)
    {
        // The level file has whole units.
        var middle = new Vector2(MathF.Round(position.X), MathF.Round(position.Z));

        if (Look(space, room, middle) is not { IsCertain: true, Span: { } below })
            return null;

        float? x = GetPush(space, room, middle, Vector2.UnitX, below.Floor, rules);
        float? z = GetPush(space, room, middle, Vector2.UnitY, below.Floor, rules);

        return (x, z) is ({ } pushX, { } pushZ) && (pushX != 0.0f || pushZ != 0.0f) ? Vector2.Normalize(new Vector2(pushX, pushZ)) : null;
    }

    // The push along an axis, or null when it is not certain.
    private static float? GetPush(LevelSpace space, Room room, Vector2 middle, Vector2 axis, float floor, FloorBalls rules)
    {
        if (LookAt(axis) is not { } high || LookAt(-axis) is not { } low)
            return null;

        float push = high.Push - low.Push;

        if (MathF.Abs(push) < LeastPush)
            return 0.0f;

        // Against a side that stops it, the ball only bounces back.
        return (push > 0.0f ? high : low).IsBlocked ? 0.0f : push;

        Side? LookAt(Vector2 direction)
        {
            Probe near = Look(space, room, middle + (direction * NearProbe));
            Probe far = Look(space, room, middle + (direction * rules.FarProbe));

            return near.IsCertain && far.IsCertain ? Side.Of(near.Span, far.Span, floor, rules.FeelCeilings) : null;
        }
    }

    private static Probe Look(LevelSpace space, Room room, Vector2 point)
    {
        int x = (int)MathF.Floor(point.X / Level.SectorSizeUnit);
        int z = (int)MathF.Floor(point.Y / Level.SectorSizeUnit);

        if (space.CellBeyond(room, new VectorInt2(x, z)) is not { } cell)
            return new Probe(null, IsCertain: true);

        // On the edge between the halves of a diagonal step the engines do not agree which half counts.
        ColumnSpan? before = ColumnAt(-Beside);
        ColumnSpan? after = ColumnAt(Beside);
        bool isCertain = before.HasValue == after.HasValue && MathF.Abs((before?.Floor ?? 0.0f) - (after?.Floor ?? 0.0f)) < LeastStep;

        return new Probe(ColumnAt(0.0f), isCertain);

        ColumnSpan? ColumnAt(float beside)
        {
            float u = ((point.X + beside) / Level.SectorSizeUnit) - x;
            float v = (point.Y / Level.SectorSizeUnit) - z;

            return cell.IsSolidAt(u, v) ? null : space.ColumnAt(cell, u, v);
        }
    }

    // The floor and the ceiling at a point, or no span in a wall.
    private readonly record struct Probe(ColumnSpan? Span, bool IsCertain);

    // How a side pushes the ball towards it, which is below 0 for a side that is higher.
    private readonly record struct Side(float Push, bool IsBlocked)
    {
        public static Side Of(ColumnSpan? near, ColumnSpan? far, float floor, bool feelsCeiling)
        {
            if (near is not { } atNear || far is not { } atFar)
                return new Side(0.0f, IsBlocked: true);

            float drop = floor - atNear.Floor;
            float farDrop = floor - atFar.Floor;
            float nearHeadroom = feelsCeiling ? atNear.Ceiling - floor : float.PositiveInfinity;
            float farHeadroom = feelsCeiling ? atFar.Ceiling - floor : float.PositiveInfinity;

            // Under a low ceiling Tomb Engine also takes a side that is far below.
            if (drop > Click && nearHeadroom >= Diameter + Click)
                return default;

            bool isBlocked = drop < -Click || farDrop < -4.0f * Click || nearHeadroom < Diameter - Click || farHeadroom < Diameter - (4.0f * Click);

            return isBlocked ? new Side(0.0f, IsBlocked: true) : new Side(drop / 2.0f, IsBlocked: false);
        }
    }
}
