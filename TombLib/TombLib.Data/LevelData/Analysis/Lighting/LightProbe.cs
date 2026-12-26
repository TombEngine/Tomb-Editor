#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>
/// Measures how much the baked light at a place of a room depends on the way a face faces: the light of the six faces that face the axis directions,
/// computed with the baking of <see cref="RoomGeometry"/>.
/// </summary>
/// <remarks>
/// The baking lights room faces with point, shadow and effect lights by distance alone (the legacy point light model of
/// <see cref="RoomGeometry.CalculateVertexColor"/>), so only sun and spot lights, whose strength on a face follows its normal, give depth.
/// </remarks>
internal static class LightProbe
{
    private static readonly Vector3[] s_normals =
    [
        Vector3.UnitY, -Vector3.UnitY, Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ
    ];

    /// <summary>Tells whether a light gives faces different light by the way they face.</summary>
    /// <param name="light">The light.</param>
    /// <returns><see langword="true"/> for a sun or a spot light that is on.</returns>
    public static bool IsDirectional(LightInstance light)
        => light.Enabled && light.Type is LightType.Sun or LightType.Spot;

    /// <summary>Gets the place where the depth of a sector is measured: its middle, <see cref="LightingThresholds.ProbeHeight"/> above its floor or halfway to its ceiling.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The column of the sector.</param>
    /// <param name="z">The row of the sector.</param>
    /// <returns>The place, in world units relative to the room.</returns>
    public static Vector3 PlaceOf(Room room, int x, int z)
    {
        Sector sector = room.Sectors[x, z];
        float floor = Average(sector.Floor);
        float ceiling = Average(sector.Ceiling);
        float lift = Math.Clamp((ceiling - floor) * 0.5f, 0.0f, LightingThresholds.ProbeHeight);

        return new Vector3((x + 0.5f) * Level.SectorSizeUnit, floor + lift, (z + 0.5f) * Level.SectorSizeUnit);
    }

    /// <summary>Measures the depth at a place: the brightness of the brightest of the six axis faces there minus that of the darkest one.</summary>
    /// <param name="room">The room.</param>
    /// <param name="lights">The lights that the baking uses.</param>
    /// <param name="place">The place, in world units relative to the room.</param>
    /// <returns>The depth in brightness, 0 when no light there depends on the way a face faces.</returns>
    public static float DepthAt(Room room, ReadOnlySpan<LightInstance> lights, Vector3 place)
    {
        // Without a sun or spot light every face gets the same light, so the six faces need not be computed.
        if (!HasDirectional(lights))
            return 0.0f;

        float brightest = float.MinValue;
        float darkest = float.MaxValue;

        foreach (Vector3 normal in s_normals)
        {
            float brightness = RoomGeometry.CalculateVertexColor(room, lights, place, normal, highQuality: false).GetLuma();

            brightest = Math.Max(brightest, brightness);
            darkest = Math.Min(darkest, brightness);
        }

        return brightest - darkest;
    }

    private static bool HasDirectional(ReadOnlySpan<LightInstance> lights)
    {
        foreach (LightInstance light in lights)
        {
            if (IsDirectional(light))
                return true;
        }

        return false;
    }

    private static float Average(SectorSurface surface)
        => (surface.XnZp + surface.XpZp + surface.XpZn + surface.XnZn) * 0.25f;
}
