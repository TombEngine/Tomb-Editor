using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Rendering.Emitters;

/// <summary>Finds the flame and smoke emitters that a frame shows: those in the view, and only the nearest ones of many.</summary>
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

    /// <summary>An emitter of the frame.</summary>
    /// <param name="Moveable">The object.</param>
    /// <param name="Look">What it shows.</param>
    /// <param name="Center">The place of the effect in the level.</param>
    /// <param name="Distance">The distance from the camera.</param>
    /// <param name="Brightness">The brightness, which is less than 1 far away.</param>
    internal readonly record struct Emitter(MoveableInstance Moveable, EmitterLook Look, Vector3 Center, float Distance, float Brightness);

    private readonly record struct Candidate(MoveableInstance Moveable, Vector3 Position, float Distance);

    private readonly Frustum _frustum = new();
    private readonly List<Candidate> _candidates = [];
    private readonly List<Emitter> _emitters = [];

    /// <summary>Finds the emitters of a frame.</summary>
    /// <param name="rooms">The visible rooms.</param>
    /// <param name="rules">The rules of the engine.</param>
    /// <param name="viewProjection">The matrix of the camera.</param>
    /// <param name="eye">The place of the camera.</param>
    /// <param name="hideHiddenRooms">Whether the rooms that the user hid show none.</param>
    /// <returns>The emitters, the nearest one first.</returns>
    public IReadOnlyList<Emitter> Find(ReadOnlySpan<Room> rooms, EmitterRules rules, in Matrix4x4 viewProjection, Vector3 eye, bool hideHiddenRooms)
    {
        _candidates.Clear();
        _emitters.Clear();
        _frustum.Update(viewProjection);

        foreach (Room room in rooms)
        {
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

            float brightness = Math.Min((EndDistance - candidate.Distance) / (EndDistance - FadeDistance), 1.0f);
            _emitters.Add(new Emitter(candidate.Moveable, look, candidate.Position + look.Offset, candidate.Distance, brightness));
        }

        return _emitters;
    }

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

            // A negative OCB of the first emitter makes a jet.
            bool isJet = kind == EmitterKind.SideFlame || (kind == EmitterKind.Flame && moveable.Ocb < 0);

            if (_frustum.Contains(new BoundingSphere(position, isJet ? JetReach : Reach)))
                _candidates.Add(new Candidate(moveable, position, distance));
        }
    }
}
