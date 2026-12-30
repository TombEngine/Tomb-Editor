#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData;

/// <summary>What an emitter shows in the game while it is active, by its slot, its OCB and its rotation.</summary>
/// <param name="Effect">What it shows.</param>
/// <param name="Offset">How far the effect is from the position of the object, in the axes of the level.</param>
/// <param name="Size">The size, where 1 is the largest fire of the game.</param>
/// <param name="Jet">The jet, when there is one. Smoke with a jet also rises in the pauses of the jet.</param>
public readonly record struct EmitterLook(EmitterEffect Effect, Vector3 Offset, float Size = 1.0f, EmitterJet? Jet = null)
{
    private const int TicksPerSecond = 30;

    /// <summary>Gets the speed to the sides with which every particle of a smoke starts, in units per tick, or zero when each one gets its own at random.</summary>
    public Vector3 Drift { get; init; }

    /// <summary>Gets the drops of a waterfall.</summary>
    public EmitterWaterfall? Waterfall { get; init; }

    /// <summary>Gets how far a swarm of flies spreads, from 0 to 8.</summary>
    public int Spread { get; init; }

    /// <summary>Gets the color of the object as Tomb Engine reads it, where one half is neutral. Only the waterfall and the fireflies use it.</summary>
    public Vector3 Color { get; init; }

    /// <summary>Finds out what a moveable of a level shows.</summary>
    /// <param name="moveable">The moveable, which is in a room.</param>
    /// <returns>What it shows, or <see langword="null"/> when it is no emitter or shows nothing.</returns>
    public static EmitterLook? Of(MoveableInstance moveable)
    {
        EmitterRules rules = moveable.Room.Level.Settings.Engine.Objects.Emitters;

        if (!rules.Slots.TryGetValue(moveable.WadObjectId.TypeId, out EmitterKind kind))
            return null;

        return kind switch
        {
            EmitterKind.Flame => OfFlame(rules.Style, moveable),
            EmitterKind.TorchFlame => OfTorch(rules.Style, moveable),
            EmitterKind.FlameGrid => rules.Style == EmitterStyle.Tr3 || moveable.Ocb == 0 ? new EmitterLook(EmitterEffect.FlameGrid, Vector3.Zero) : null,
            EmitterKind.SideFlame => OfSideFlame(moveable),
            EmitterKind.Waterfall => OfWaterfall(moveable),
            EmitterKind.Fireflies => OfFireflies(moveable),
            _ => OfSmoke(rules.Style, kind, moveable)
        };
    }

    private static EmitterLook? OfFlame(EmitterStyle style, MoveableInstance moveable)
    {
        if (style == EmitterStyle.Sprites)
            return new EmitterLook(EmitterEffect.FlameSprite, Vector3.Zero);

        // Tomb Engine lifts the first emitter a little too.
        Vector3 lift = style == EmitterStyle.TombEngine ? new Vector3(0.0f, 64.0f, 0.0f) : Vector3.Zero;

        // The games before Tomb Raider 4 have no OCB.
        if (moveable.Ocb >= 0 || style == EmitterStyle.Tr3)
        {
            Vector3 offset = style == EmitterStyle.Tr5 && moveable.Ocb == 33 ? MoveForward(moveable, 144.0f) - new Vector3(0.0f, 32.0f, 0.0f) : lift;
            return new EmitterLook(EmitterEffect.Fire, offset);
        }

        return OfFlameJet(style, moveable, lift);
    }

    // The lowest three bits of the negated OCB are the kind of the jet, and the others the length of the pauses.
    private static EmitterLook OfFlameJet(EmitterStyle style, MoveableInstance moveable, Vector3 lift)
    {
        int code = -moveable.Ocb;
        int kind = code & 7;
        Vector3 offset = kind == 7 ? lift + MoveForward(moveable, 512.0f) : lift;
        Vector3 direction = kind == 1 ? Vector3.UnitY : GetFlameDirection(style, moveable);

        if (kind is 2 or 7)
            return new EmitterLook(EmitterEffect.FlameJet, offset, 1.0f, EmitterJet.Steady(direction));

        int seconds = code >> 3;

        (int shortest, int longest) = style == EmitterStyle.TombEngine
            ? kind == 0 ? (seconds * TicksPerSecond, (seconds + 1) * TicksPerSecond) : (2 * TicksPerSecond, 4 * TicksPerSecond)
            : seconds == 0 ? (60, 123) : (seconds * TicksPerSecond, (seconds * TicksPerSecond) + 31);

        return new EmitterLook(EmitterEffect.FlameJet, offset, 1.0f, new EmitterJet(direction, 150, 213, shortest, longest));
    }

    private static EmitterLook? OfTorch(EmitterStyle style, MoveableInstance moveable)
    {
        if (style == EmitterStyle.Tr3)
            return new EmitterLook(EmitterEffect.TorchFire, GetForward(moveable.RotationY) * 288.0f);

        const short Moving = 2;
        const short InPlace = 123;

        // A negative OCB flips the rooms and burns nowhere.
        if (moveable.Ocb < 0)
            return null;

        // It creeps along the floor, so it burns lower than the others.
        if (moveable.Ocb == Moving)
            return style == EmitterStyle.Tr5 ? null : new EmitterLook(EmitterEffect.MovingFire, new Vector3(0.0f, 32.0f, 0.0f) + MoveForward(moveable, 80.0f));

        var offset = new Vector3(0.0f, 64.0f, 0.0f);

        if (moveable.Ocb != InPlace)
            offset += MoveForward(moveable, 256.0f);

        return new EmitterLook(EmitterEffect.Fire, offset, GetTorchSize(style, moveable.Ocb));
    }

    private static float GetTorchSize(EmitterStyle style, short ocb)
        => (style, ocb) switch
        {
            (EmitterStyle.TombEngine, 1) => 0.5f,
            (EmitterStyle.TombEngine, 3) => 0.25f,
            (EmitterStyle.TombEngine, 4 or 123) => 0.125f,
            (EmitterStyle.TombEngine, _) => 1.0f,
            (_, 1) => 0.25f,
            _ => 0.5f
        };

    private static EmitterLook OfSideFlame(MoveableInstance moveable)
    {
        Vector3 forward = GetForward(moveable.RotationY);
        return new EmitterLook(EmitterEffect.SideFlame, forward * 640.0f, 1.0f, new EmitterJet(-forward, 64, 64, 60, 60));
    }

    private static EmitterLook? OfSmoke(EmitterStyle style, EmitterKind kind, MoveableInstance moveable)
    {
        EmitterEffect effect = kind switch
        {
            EmitterKind.WhiteSmoke => EmitterEffect.WhiteSmoke,
            EmitterKind.BlackSmoke => EmitterEffect.BlackSmoke,
            _ => EmitterEffect.Steam
        };

        // The later games send out bubbles in the water.
        if (moveable.Room.Properties.Type == RoomType.Water && (style == EmitterStyle.TombEngine || (style != EmitterStyle.Tr3 && kind == EmitterKind.Steam)))
            return null;

        return style switch
        {
            EmitterStyle.TombEngine when moveable.Ocb != 0 => new EmitterLook(effect, Vector3.Zero, 1.0f, GetSmokeJet(GetTiltedDirection(moveable), Math.Abs((int)moveable.Ocb) >> 4)),
            EmitterStyle.Tr4 when kind == EmitterKind.Steam => OfSteamOfTr4(moveable),
            EmitterStyle.Tr5 => OfSmokeOfTr5(effect, moveable),
            _ => new EmitterLook(effect, Vector3.Zero)
        };
    }

    private static EmitterLook OfSteamOfTr4(MoveableInstance moveable)
    {
        const float Distance = 320.0f;

        // With a negative OCB, the first burst comes only after more than half an hour. Until then the usual smoke rises where the jet would start.
        return moveable.Ocb < 0 && (moveable.Ocb & 8) != 0
            ? new EmitterLook(EmitterEffect.Steam, MoveForward(moveable, Distance))
            : OfSteam(moveable, Distance);
    }

    private static EmitterLook? OfSmokeOfTr5(EmitterEffect effect, MoveableInstance moveable)
    {
        const short Drifting = 111;

        if (moveable.Ocb == Drifting)
            return new EmitterLook(effect, MoveForward(moveable, 512.0f)) { Drift = GetForward(moveable.RotationY) * -16.0f };

        if (effect != EmitterEffect.Steam)
            return new EmitterLook(effect, Vector3.Zero);

        // The game sets bit 2 for a steam without a pause. A steam that has the bit and a pause never starts.
        bool neverStarts = (moveable.Ocb & 12) == 12 && moveable.Ocb >> 4 > 0;

        // With a negative OCB, bit 3 makes a jet of another kind, which the view does not show.
        bool isOther = moveable.Ocb < 0 && (moveable.Ocb & 8) != 0;
        return neverStarts || isOther ? null : OfSteam(moveable, 256.0f);
    }

    // Bit 3 of the OCB of a steam emitter blows the steam out of a wall, and the bits above it are the pause.
    private static EmitterLook OfSteam(MoveableInstance moveable, float distance)
        => (moveable.Ocb & 8) == 0
            ? new EmitterLook(EmitterEffect.Steam, Vector3.Zero)
            : new EmitterLook(EmitterEffect.Steam, MoveForward(moveable, distance), 1.0f, GetSmokeJet(-GetForward(moveable.RotationY), moveable.Ocb >> 4));

    private static EmitterJet GetSmokeJet(Vector3 direction, int pause)
        => pause == 0 ? EmitterJet.Steady(direction) : new EmitterJet(direction, 30, 93, pause, pause);

    // The games of the fourth generation know a jet of fire only along the axes and take the X axis for every other rotation.
    private static Vector3 GetFlameDirection(EmitterStyle style, MoveableInstance moveable)
    {
        if (style == EmitterStyle.TombEngine)
            return GetTiltedDirection(moveable);

        return IsAlongAxis(moveable.RotationY) ? -GetForward(moveable.RotationY) : Vector3.UnitX;
    }

    private static EmitterLook OfWaterfall(MoveableInstance moveable)
    {
        const float Click = 256.0f;
        const float LeastWidth = Click / 10.0f;
        const float Speed = 12.5f;

        // The speed along the direction of the object. What the tilt takes away from it does not go into the fall.
        Vector3 forward = GetForward(moveable.RotationY) * MathF.Cos(moveable.RotationX * MathF.PI / 180.0f);
        Vector3 across = Vector3.Transform(Vector3.UnitX, moveable.RotationMatrix);

        return new EmitterLook(EmitterEffect.Waterfall, new Vector3(0.0f, 64.0f, 0.0f))
        {
            Waterfall = new EmitterWaterfall(MathF.Max(moveable.Ocb * Click, LeastWidth), across, forward * Speed, HasLargeDrops: moveable.Ocb >= 10),
            Color = moveable.Color / 2.0f
        };
    }

    private static EmitterLook OfFireflies(MoveableInstance moveable)
        => new(moveable.Ocb < 0 ? EmitterEffect.DarkFlies : EmitterEffect.Fireflies, new Vector3(0.0f, 200.0f, 0.0f))
        {
            Spread = Math.Min(Math.Abs((int)moveable.Ocb), 8),
            Color = moveable.Color / 2.0f
        };

    // Tomb Engine blows out behind the object, whatever its tilt.
    private static Vector3 GetTiltedDirection(MoveableInstance moveable)
        => GetForward(moveable.RotationY + 180.0f, -moveable.RotationX);

    // Only an emitter that looks along an axis is moved away from its place.
    private static Vector3 MoveForward(MoveableInstance moveable, float distance)
        => IsAlongAxis(moveable.RotationY) ? GetForward(moveable.RotationY) * distance : Vector3.Zero;

    // The level file holds a rotation in 65536ths of a turn.
    private static bool IsAlongAxis(float rotationY)
        => (ushort)(long)MathF.Round(rotationY * 65536.0f / 360.0f) % 16384 == 0;

    private static Vector3 GetForward(float rotationY, float up = 0.0f)
    {
        (float sin, float cos) = MathF.SinCos(rotationY * MathF.PI / 180.0f);
        (float height, float length) = MathF.SinCos(up * MathF.PI / 180.0f);
        return new Vector3(sin * length, height, cos * length);
    }
}
