#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>The estimated light of one sector of a room (<see cref="RoomLightEstimate"/>).</summary>
/// <param name="X">The column of the sector in the room.</param>
/// <param name="Z">The row of the sector in the room.</param>
/// <param name="Brightness">
/// The mean brightness of the floor of the sector (the luma of <paramref name="Color"/>), or <see langword="null"/> when the sector draws no floor face,
/// as over an opening in the floor or beside a wall portal.
/// </param>
/// <param name="Color">The mean baked color of the floor of the sector, each component from 0 to 2 where 1 is normal brightness; black without a floor face.</param>
/// <param name="Depth">
/// How much brighter the brightest of the six faces that face the axis directions at the probe of the sector is than the darkest one: 0 when the light
/// does not depend on the way a face faces.
/// </param>
public sealed record SectorLight(int X, int Z, float? Brightness, Vector3 Color, float Depth);
