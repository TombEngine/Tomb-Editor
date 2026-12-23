#nullable enable

using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Seams;

/// <summary>A face of the geometry of a room, by its room, its sector and its face id.</summary>
/// <param name="Room">The room of the face.</param>
/// <param name="Sector">The sector of the face, in the coordinates of its room.</param>
/// <param name="Face">The face of the sector.</param>
public readonly record struct SeamFace(Room Room, VectorInt2 Sector, SectorFace Face);
