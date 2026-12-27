#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Lighting;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>What the light of the objects in a room depends on in the room itself, as it is at one moment: two moments compare as equal when the objects have the same light.</summary>
public sealed class RoomLightState : IEquatable<RoomLightState>
{
    private readonly Vector3 _ambientLight;
    private readonly int _numXSectors;
    private readonly int _numZSectors;
    private readonly RoomFaces? _faces;
    private readonly int _facesVersion;
    private readonly ObjectLightSource[] _lights;

    /// <summary>Initializes a new instance of the <see cref="RoomLightState"/> class with what a room has now.</summary>
    /// <param name="room">The room.</param>
    public RoomLightState(Room room)
    {
        var lights = new List<ObjectLightSource>();
        bool hasShadows = false;

        foreach (var instance in room.Objects)
        {
            if (instance is not LightInstance light || !(light.IsStaticallyUsed || light.IsUsedForImportedGeometry))
                continue;

            var source = LitRoomState.BakedLight.Of(room, light, highQuality: false);

            lights.Add(new ObjectLightSource(source, light.IsStaticallyUsed, light.IsUsedForImportedGeometry));
            hasShadows |= source.ThrowsShadows;
        }

        _ambientLight = room.Properties.AmbientLight;
        _numXSectors = room.NumXSectors;
        _numZSectors = room.NumZSectors;
        _lights = [.. lights];

        // The sectors matter only where they throw a shadow, and the faces are built anew when they change.
        if (hasShadows)
        {
            _faces = room.Drawn;
            _facesVersion = _faces.Version;
        }
    }

    /// <inheritdoc/>
    public bool Equals(RoomLightState? other)
        => ReferenceEquals(this, other) || (other is not null && _ambientLight == other._ambientLight && _numXSectors == other._numXSectors && _numZSectors == other._numZSectors
        && ReferenceEquals(_faces, other._faces) && _facesVersion == other._facesVersion && _lights.AsSpan().SequenceEqual(other._lights));

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => Equals(obj as RoomLightState);

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(_ambientLight, _numXSectors, _numZSectors, _facesVersion, _lights.Length);

    private readonly record struct ObjectLightSource(LitRoomState.BakedLight Light, bool IsStatic, bool IsForImportedGeometry);
}
