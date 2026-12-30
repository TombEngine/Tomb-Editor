using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Rendering.Emitters;

/// <summary>Finds the emitters that a frame shows: those in the view, and only the nearest ones of many.</summary>
internal sealed class VisibleEmitters
{
    /// <summary>The number of emitters that a frame shows at most.</summary>
    public const int Limit = 64;

    // From the first distance on, an emitter gets darker until it is gone at the second one.
    private const float FadeDistance = 30.0f * Level.SectorSizeUnit;
    private const float EndDistance = 40.0f * Level.SectorSizeUnit;

    // How far an effect can be from the position of its object.
    private const float Reach = 1.75f * Level.SectorSizeUnit;
    private const float JetReach = 4.0f * Level.SectorSizeUnit;
    private const float StrongSteamReach = 7.0f * Level.SectorSizeUnit;
    private const float FlyReach = 2.5f * Level.SectorSizeUnit;

    /// <summary>An emitter of the frame.</summary>
    /// <param name="Moveable">The object.</param>
    /// <param name="Look">What it shows.</param>
    /// <param name="Center">The place of the effect in the level.</param>
    /// <param name="Distance">The distance from the camera.</param>
    /// <param name="Brightness">The brightness, which is less than 1 far away.</param>
    /// <param name="Fall">How far the drops fall, when it is a waterfall.</param>
    internal readonly record struct Emitter(MoveableInstance Moveable, EmitterLook Look, Vector3 Center, float Distance, float Brightness, WaterfallFall? Fall);

    private readonly record struct Candidate(MoveableInstance Moveable, Vector3 Position, float Distance);

    private readonly Frustum _frustum = new();
    private readonly List<Candidate> _candidates = [];
    private readonly List<Emitter> _emitters = [];
    private readonly WaterfallFalls _falls = new();

    /// <summary>Gets the emitters of the frame, the nearest one first.</summary>
    public IReadOnlyList<Emitter> Emitters
        => _emitters;

    /// <summary>Finds the emitters of a frame.</summary>
    /// <param name="rooms">The rooms that the view shows. An emitter outside of the view can blow into it.</param>
    /// <param name="rules">The rules of the engine.</param>
    /// <param name="viewProjection">The matrix of the camera.</param>
    /// <param name="eye">The place of the camera.</param>
    /// <param name="hideHiddenRooms">Whether the rooms that the user hid show none.</param>
    /// <returns>The emitters, the nearest one first.</returns>
    public IReadOnlyList<Emitter> Find(ReadOnlySpan<Room> rooms, EmitterRules rules, in Matrix4x4 viewProjection, Vector3 eye, bool hideHiddenRooms)
    {
        Clear();
        _frustum.Update(viewProjection);
        bool isFlipped = false;

        foreach (Room room in rooms)
        {
            isFlipped |= room.IsAlternate;

            if (!hideHiddenRooms || !room.Properties.Hidden)
                AddCandidates(room, rules, eye);
        }

        _candidates.Sort(static (left, right) => left.Distance.CompareTo(right.Distance));

        foreach (Candidate candidate in _candidates)
        {
            if (_emitters.Count == Limit)
                break;

            if (EmitterLook.Of(candidate.Moveable) is not { } look)
                continue;

            Vector3 center = candidate.Position + look.Offset;
            WaterfallFall? fall = look.Waterfall is { } waterfall ? _falls.Get(candidate.Moveable, waterfall, center, isFlipped) : null;

            if (fall is not null && (fall.Deepest < 0.0f || !_frustum.Contains(fall.Bounds)))
                continue;

            float brightness = Math.Min((EndDistance - candidate.Distance) / (EndDistance - FadeDistance), 1.0f);
            _emitters.Add(new Emitter(candidate.Moveable, look, center, candidate.Distance, brightness, fall));
        }

        return _emitters;
    }

    /// <summary>Forgets the emitters of the last frame, which hold their level.</summary>
    public void Clear()
    {
        _candidates.Clear();
        _emitters.Clear();
    }

    /// <summary>Forgets how far the drops of the waterfalls fall (<see cref="WaterfallFalls"/>).</summary>
    public void ForgetFalls()
        => _falls.Forget();

    /// <summary>Gets how far from the position of its object an emitter can show something.</summary>
    /// <param name="style">The family of the game.</param>
    /// <param name="kind">The emitter.</param>
    /// <param name="ocb">The OCB of the object.</param>
    internal static float GetReach(EmitterStyle style, EmitterKind kind, short ocb)
        => kind switch
        {
            EmitterKind.SideFlame => JetReach,

            // A waterfall is looked at again when its floor is known.
            EmitterKind.Waterfall => (Math.Max((int)ocb, 1) * Level.SectorSizeUnit / 8.0f) + WaterfallFalls.MaxDepth + Reach,
            EmitterKind.Fireflies => FlyReach,

            // A negative OCB of the first emitter makes a jet.
            EmitterKind.Flame when ocb < 0 => JetReach,

            // Bit 3 of the OCB blows the steam out of a wall, and in Tomb Engine every OCB does so with every smoke.
            EmitterKind.Steam when style == EmitterStyle.Tr5 && (ocb & 8) != 0 => StrongSteamReach,
            EmitterKind.Steam when style == EmitterStyle.Tr4 && (ocb & 8) != 0 => JetReach,
            EmitterKind.WhiteSmoke or EmitterKind.BlackSmoke or EmitterKind.Steam when style == EmitterStyle.TombEngine && ocb != 0 => JetReach,
            _ => Reach
        };

    private void AddCandidates(Room room, EmitterRules rules, Vector3 eye)
    {
        IReadOnlyList<PositionBasedObjectInstance> objects = room.Objects;

        for (int index = 0; index < objects.Count; index++)
        {
            if (objects[index] is not MoveableInstance moveable || !rules.Slots.TryGetValue(moveable.WadObjectId.TypeId, out EmitterKind kind))
                continue;

            Vector3 position = room.WorldPos + moveable.Position;
            float distance = Vector3.Distance(eye, position);

            if (distance >= EndDistance)
                continue;

            if (_frustum.Contains(new BoundingSphere(position, GetReach(rules.Style, kind, moveable.Ocb))))
                _candidates.Add(new Candidate(moveable, position, distance));
        }
    }
}
