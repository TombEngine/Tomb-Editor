#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Lighting;

/// <summary>
/// Everything that a relight calculated the light of the vertices of a room from (the ambient light, the lights, the sectors that throw shadows, and the faces), with the
/// light of each vertex before the vertices at one position share their average. The next relight compares the room with it (<see cref="CompareWith"/>) and calculates only
/// the vertices whose light can differ. The comparison finds every change by itself, so nobody who edits a room has to report what changed.
/// </summary>
internal sealed class LitRoomState
{
    private readonly Vector3 _ambientLight;
    private readonly BakedLight[] _lights;
    private readonly ShadowSector[,] _sectors;
    private readonly Vector3[] _positions;
    private readonly SectorFaceIdentity[] _faces;
    private readonly VertexRange[] _faceVertices;

    /// <summary>
    /// Initializes a new instance of the <see cref="LitRoomState"/> class with a copy of what the relight of a room reads. The colors are still to be filled in.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="geometry">The geometry that is lit, which was built from the room.</param>
    /// <param name="lights">The lights that the relight uses, in their order.</param>
    /// <param name="highQuality">Whether the relight uses the quality of the lights and not the one of the fast preview.</param>
    public LitRoomState(Room room, RoomGeometry geometry, LightInstance[] lights, bool highQuality)
    {
        _ambientLight = room.Properties.AmbientLight;
        _lights = Array.ConvertAll(lights, light => BakedLight.Of(room, light, highQuality));
        _sectors = new ShadowSector[room.NumXSectors, room.NumZSectors];
        _positions = [.. geometry.VertexPositions];
        _faces = [.. geometry.VertexRangeLookup.Keys];
        _faceVertices = [.. geometry.VertexRangeLookup.Values];
        Colors = new Vector3[_positions.Length];

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
                _sectors[x, z] = ShadowSector.Of(room.Sectors[x, z]);
        }
    }

    /// <summary>Gets the light of each vertex before the vertices at one position share their average.</summary>
    public Vector3[] Colors { get; }

    /// <summary>Finds what is still valid of the light of an earlier relight.</summary>
    /// <param name="earlier">The state of the earlier relight, of the same room.</param>
    /// <returns>The light that this relight can keep, or <see langword="null"/> when every vertex must be calculated again.</returns>
    public KeptLight? CompareWith(LitRoomState earlier)
    {
        if (_ambientLight != earlier._ambientLight || !TryFindChangedArea(earlier, out RectangleInt2? changedArea))
            return null;

        BakedLight[] shadowing = [];

        if (changedArea is { } area)
        {
            shadowing = Array.FindAll(_lights, static light => light.ThrowsShadows);

            // The shadows of a sun reach across the whole room.
            if (Array.Exists(shadowing, static light => light.Type == LightType.Sun))
                return null;

            shadowing = Array.FindAll(shadowing, light => light.ReachesArea(area));
        }

        return new KeptLight(earlier.Colors, FindSameVertices(earlier), FindChangedLights(earlier), shadowing, changedArea ?? default);
    }

    // The sectors outside of the area throw the same shadows as before. Fails for a room of another size, whose sectors cannot be compared.
    private bool TryFindChangedArea(LitRoomState earlier, out RectangleInt2? area)
    {
        area = null;

        if (_sectors.GetLength(0) != earlier._sectors.GetLength(0) || _sectors.GetLength(1) != earlier._sectors.GetLength(1))
            return false;

        for (int x = 0; x < _sectors.GetLength(0); x++)
        {
            for (int z = 0; z < _sectors.GetLength(1); z++)
            {
                if (_sectors[x, z] == earlier._sectors[x, z])
                    continue;

                var sector = new RectangleInt2(x, z, x, z);
                area = area?.Union(sector) ?? sector;
            }
        }

        return true;
    }

    // The lights, in their earlier and in their new state, that a vertex must not be in reach of to keep its light. A vertex adds up the lights in their order, and another
    // order can round differently, so a light that only has another place among the lights counts as changed.
    private BakedLight[] FindChangedLights(LitRoomState earlier)
    {
        BakedLight[] old = earlier._lights;
        var changed = new List<BakedLight>();

        if (old.Length == _lights.Length)
        {
            for (int i = 0; i < old.Length; i++)
            {
                if (old[i] != _lights[i])
                    changed.AddRange([old[i], _lights[i]]);
            }

            return [.. changed];
        }

        // Lights were added or deleted: every light between the first and the last difference.
        int start = old.AsSpan().CommonPrefixLength(_lights);
        int end = 0;

        while (end < Math.Min(old.Length, _lights.Length) - start && old[^(end + 1)] == _lights[^(end + 1)])
            end++;

        return [.. old[start..^end], .. _lights[start..^end]];
    }

    // For each triangle the first vertex that it had in the earlier geometry, or -1 for a triangle of a new face or of a face with another shape. Both lists of faces are sorted.
    private int[] FindSameVertices(LitRoomState earlier)
    {
        var earlierVertices = new int[_positions.Length / 3];
        int old = 0;

        Array.Fill(earlierVertices, -1);

        for (int face = 0; face < _faces.Length; face++)
        {
            while (old < earlier._faces.Length && earlier._faces[old] < _faces[face])
                old++;

            if (old == earlier._faces.Length)
                break;

            VertexRange vertices = _faceVertices[face];
            VertexRange oldVertices = earlier._faceVertices[old];

            if (earlier._faces[old] != _faces[face]
                || !_positions.AsSpan(vertices.Start, vertices.Count).SequenceEqual(earlier._positions.AsSpan(oldVertices.Start, oldVertices.Count)))
            {
                continue;
            }

            for (int i = 0; i < vertices.Count; i += 3)
                earlierVertices[(vertices.Start + i) / 3] = oldVertices.Start + i;
        }

        return earlierVertices;
    }

    /// <summary>
    /// The light of an earlier relight that is still valid.
    /// </summary>
    /// <param name="earlierColors">The light of each vertex of the earlier relight.</param>
    /// <param name="earlierVertices">For each triangle its first vertex in the earlier relight, or -1.</param>
    /// <param name="changedLights">The earlier and the new state of the lights that changed.</param>
    /// <param name="shadowingLights">The lights whose shadows can have changed with the sectors.</param>
    /// <param name="changedArea">The sectors that changed.</param>
    public sealed class KeptLight(Vector3[] earlierColors, int[] earlierVertices, BakedLight[] changedLights, BakedLight[] shadowingLights, RectangleInt2 changedArea)
    {
        /// <summary>Gets the light of a vertex, when it is the same as after the earlier relight.</summary>
        /// <param name="vertex">The index of the vertex.</param>
        /// <param name="position">The position of the vertex.</param>
        /// <param name="color">The light of the vertex.</param>
        /// <returns><see langword="true"/> when the light is the same; otherwise the vertex must be calculated.</returns>
        public bool TryGet(int vertex, Vector3 position, out Vector3 color)
        {
            int earlier = earlierVertices[vertex / 3];
            color = default;

            if (earlier < 0)
                return false;

            foreach (BakedLight light in changedLights)
            {
                if (light.Reaches(position))
                    return false;
            }

            foreach (BakedLight light in shadowingLights)
            {
                if (light.Reaches(position) && light.ShinesThrough(changedArea, position))
                    return false;
            }

            color = earlierColors[earlier + (vertex % 3)];
            return true;
        }
    }

    /// <summary>
    /// What the calculation reads of a light.
    /// </summary>
    public readonly record struct BakedLight(LightType Type, bool Enabled, Vector3 Position, Vector3 Color, float Intensity, float InnerRange, float OuterRange,
        float InnerAngle, float OuterAngle, float RotationX, float RotationY, bool IsObstructedByRoomGeometry, int SamplesPerAxis)
    {
        // A ray reads the sectors between a vertex and a sample of the light. The outermost sample is half a sector away from the light on both axes, and the whole-number
        // steps along the ray are off by less than a sector.
        private const float ShadowMargin = 2.0f * Level.SectorSizeUnit;

        public static BakedLight Of(Room room, LightInstance light, bool highQuality)
            => new(light.Type, light.Enabled, light.Position, light.Color, light.Intensity, light.InnerRange, light.OuterRange,
                light.InnerAngle, light.OuterAngle, light.RotationX, light.RotationY, light.IsObstructedByRoomGeometry, LightObstruction.GetSamplesPerAxis(room, light, highQuality));

        /// <summary>Gets a value indicating whether sectors can keep the light from a vertex.</summary>
        public bool ThrowsShadows
            => Enabled && IsObstructedByRoomGeometry && Type is not (LightType.Effect or LightType.FogBulb);

        /// <summary>Checks whether the light can add something to a vertex.</summary>
        public bool Reaches(Vector3 position)
            => Enabled && Type switch
            {
                LightType.Sun => true,
                LightType.FogBulb => false,
                _ => !VertexLighting.IsOutOfReach((position - Position).Length(), OuterRange)
            };

        /// <summary>Checks whether the light can reach a vertex past a sector of an area.</summary>
        public bool ReachesArea(RectangleInt2 area)
        {
            var reach = new Vector3(OuterRange * Level.SectorSizeUnit);
            return Crosses(area, Position - reach, Position + reach);
        }

        /// <summary>Checks whether the ray between the light and a vertex can read a sector of an area.</summary>
        public bool ShinesThrough(RectangleInt2 area, Vector3 vertex)
            => Crosses(area, Vector3.Min(Position, vertex), Vector3.Max(Position, vertex));

        private static bool Crosses(RectangleInt2 area, Vector3 min, Vector3 max)
            => !(max.X + ShadowMargin < area.X0 * Level.SectorSizeUnit || min.X - ShadowMargin > (area.X1 + 1) * Level.SectorSizeUnit
            || max.Z + ShadowMargin < area.Y0 * Level.SectorSizeUnit || min.Z - ShadowMargin > (area.Y1 + 1) * Level.SectorSizeUnit);
    }

    // What the calculation reads of a sector to find the shadows.
    private readonly record struct ShadowSector(bool IsWall, int FloorMin, int CeilingMax,
        int FloorXnZp, int FloorXpZp, int FloorXpZn, int FloorXnZn, int CeilingXnZp, int CeilingXpZp, int CeilingXpZn, int CeilingXnZn)
    {
        public static ShadowSector Of(Sector sector)
            => new(sector.Type == SectorType.Wall, sector.Floor.Min, sector.Ceiling.Max,
                sector.Floor.XnZp, sector.Floor.XpZp, sector.Floor.XpZn, sector.Floor.XnZn,
                sector.Ceiling.XnZp, sector.Ceiling.XpZp, sector.Ceiling.XpZn, sector.Ceiling.XnZn);
    }
}
