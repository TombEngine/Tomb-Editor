#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>What the game can light the objects of a room with, as it is at one moment: two moments compare as equal when it is the same.</summary>
public sealed class RoomGameLights : IEquatable<RoomGameLights>
{
    /// <summary>Initializes a new instance of the <see cref="RoomGameLights"/> class with the lights of a room itself.</summary>
    /// <param name="room">The room.</param>
    /// <param name="rules">The rules of the engine.</param>
    public RoomGameLights(Room room, LightRules rules)
    {
        var lights = new List<GameLight>();

        foreach (PositionBasedObjectInstance instance in room.Objects)
        {
            if (instance is LightInstance light && GameLight.Of(light, rules) is { } known)
                lights.Add(known);
        }

        AmbientLight = room.Properties.AmbientLight;
        Lighting = rules.ObjectLighting;
        Lights = [.. lights];
    }

    /// <summary>Initializes a new instance of the <see cref="RoomGameLights"/> class with the lights of a room and of the rooms around it.</summary>
    /// <param name="room">The lights of the room.</param>
    /// <param name="neighbors">The lights of the other rooms.</param>
    public RoomGameLights(RoomGameLights room, IEnumerable<RoomGameLights> neighbors)
    {
        var lights = new List<GameLight>(room.Lights);

        foreach (RoomGameLights neighbor in neighbors)
        {
            foreach (GameLight light in neighbor.Lights)
                lights.Add(light with { IsOfNeighbor = true });
        }

        AmbientLight = room.AmbientLight;
        Lighting = room.Lighting;
        Lights = [.. lights];
    }

    /// <summary>Gets the ambient light of the room.</summary>
    public Vector3 AmbientLight { get; }

    /// <summary>Gets the way in which the game uses the lights.</summary>
    public ObjectLighting Lighting { get; }

    /// <summary>Gets the lights of the room in their order, followed by those of its neighbors.</summary>
    public GameLight[] Lights { get; }

    /// <summary>Tells whether a room still has these lights, without those of its neighbors. It takes no memory, so it can be asked in each frame.</summary>
    /// <param name="room">The room.</param>
    /// <param name="rules">The rules of the engine.</param>
    public bool IsStillOf(Room room, LightRules rules)
    {
        if (AmbientLight != room.Properties.AmbientLight || !ReferenceEquals(Lighting, rules.ObjectLighting))
            return false;

        IReadOnlyList<PositionBasedObjectInstance> objects = room.Objects;
        int count = 0;

        for (int i = 0; i < objects.Count; i++)
        {
            if (objects[i] is not LightInstance light || GameLight.Of(light, rules) is not { } known)
                continue;

            if (count == Lights.Length || Lights[count] != known)
                return false;

            count++;
        }

        return count == Lights.Length;
    }

    /// <inheritdoc/>
    public bool Equals(RoomGameLights? other)
        => ReferenceEquals(this, other) || (other is not null && AmbientLight == other.AmbientLight && ReferenceEquals(Lighting, other.Lighting) && Lights.AsSpan().SequenceEqual(other.Lights));

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => Equals(obj as RoomGameLights);

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(AmbientLight, Lighting, Lights.Length);
}
