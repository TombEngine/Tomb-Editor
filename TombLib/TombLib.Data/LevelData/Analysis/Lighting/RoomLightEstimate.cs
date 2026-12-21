#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>
/// The light that a room will have, estimated per sector with the baking of the editor and the compilers (<see cref="RoomGeometry.CalculateVertexColors"/>):
/// the brightness and color of the floor of each sector, and how much the light there depends on the way a face faces (its depth).
/// </summary>
/// <remarks>
/// <para>
/// The estimate computes the baked vertex colors of the room afresh, at the preview quality of the editor (one shadow ray per light), and leaves the
/// colors that the room holds alone. The floor of a sector is the area-weighted mean of the colors of its floor triangles, which is the mean of the color
/// that the engine spreads across them. The compiled level bakes with the soft shadows of the light quality settings unless the level is compiled in
/// fast mode, so the edges of shadows can differ a little.
/// </para>
/// <para>
/// Only the room geometry is estimated: static meshes, imported geometry and moveables are lit differently, and what the engine adds in the game (the
/// light effects of the room, flares and fire, the water tint) is left out.
/// </para>
/// </remarks>
public sealed class RoomLightEstimate
{
    private static readonly SectorFace[] s_floorFaces = [SectorFace.Floor, SectorFace.Floor_Triangle2];

    private readonly SectorLight?[,] _sectors;
    private readonly List<SectorLight> _list;

    private RoomLightEstimate(Room room, LightInstance[] bakedLights, SectorLight?[,] sectors, List<SectorLight> list)
    {
        Room = room;
        BakedLights = bakedLights;
        _sectors = sectors;
        _list = list;
    }

    /// <summary>Gets the room.</summary>
    public Room Room { get; }

    /// <summary>Gets the lights that the baking of the room uses: those whose static switch is on, in the order of the objects of the room.</summary>
    public IReadOnlyList<LightInstance> BakedLights { get; }

    /// <summary>Gets the sectors that are no full wall, by column and then by row.</summary>
    public IReadOnlyList<SectorLight> Sectors
        => _list;

    /// <summary>Estimates the light of a room.</summary>
    /// <param name="room">The room, whose geometry is built.</param>
    /// <returns>The estimate.</returns>
    public static RoomLightEstimate Of(Room room)
    {
        RoomGeometry geometry = room.RoomGeometry;
        LightInstance[] lights = RoomGeometry.GetBakedLights(room);
        var colors = new Vector3[geometry.VertexPositions.Count];

        geometry.CalculateVertexColors(room, highQuality: false, colors);

        var sectors = new SectorLight?[room.NumXSectors, room.NumZSectors];
        var list = new List<SectorLight>();

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                if (room.Sectors[x, z].IsFullWall)
                    continue;

                Vector3? floor = FloorColor(geometry, colors, x, z);
                float depth = LightProbe.DepthAt(room, lights, LightProbe.PlaceOf(room, x, z));
                var sector = new SectorLight(x, z, floor?.GetLuma(), floor ?? Vector3.Zero, depth);

                sectors[x, z] = sector;
                list.Add(sector);
            }
        }

        return new RoomLightEstimate(room, lights, sectors, list);
    }

    /// <summary>Gets the estimate of a sector.</summary>
    /// <param name="x">The column of the sector.</param>
    /// <param name="z">The row of the sector.</param>
    /// <returns>The estimate, or <see langword="null"/> for a full wall.</returns>
    public SectorLight? At(int x, int z)
        => _sectors[x, z];

    /// <summary>Measures the mean depth of the room with another set of baked lights, as if the room had them instead of its own.</summary>
    /// <param name="lights">The lights.</param>
    /// <returns>The mean depth over the sectors that are no full wall, 0 for a room without one.</returns>
    public float MeanDepthWith(ReadOnlySpan<LightInstance> lights)
    {
        if (_list.Count == 0)
            return 0.0f;

        float sum = 0.0f;

        foreach (SectorLight sector in _list)
            sum += LightProbe.DepthAt(Room, lights, LightProbe.PlaceOf(Room, sector.X, sector.Z));

        return sum / _list.Count;
    }

    // The area-weighted mean of the colors of the floor triangles of a sector, not above 2, or null when the sector draws no floor.
    private static Vector3? FloorColor(RoomGeometry geometry, Vector3[] colors, int x, int z)
    {
        Vector3 sum = Vector3.Zero;
        float area = 0.0f;

        foreach (SectorFace face in s_floorFaces)
        {
            if (!geometry.VertexRangeLookup.TryGetValue(new SectorFaceIdentity(x, z, face), out VertexRange range))
                continue;

            for (int index = range.Start; index < range.Start + range.Count; index += 3)
            {
                Vector3 p0 = geometry.VertexPositions[index];
                float triangleArea = Vector3.Cross(geometry.VertexPositions[index + 1] - p0, geometry.VertexPositions[index + 2] - p0).Length() * 0.5f;

                sum += (colors[index] + colors[index + 1] + colors[index + 2]) * (triangleArea / 3.0f);
                area += triangleArea;
            }
        }

        return area > 0.0f ? Vector3.Min(sum / area, new Vector3(2.0f)) : null;
    }
}
