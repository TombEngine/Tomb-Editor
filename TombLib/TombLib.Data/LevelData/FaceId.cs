#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData;

/// <summary>
/// The name of a face in the face list of a room (<see cref="RoomFaces"/>). Names sort by the sector and then by the number of the face.
/// </summary>
/// <remarks>Code that needs the sector of a face asks <see cref="TryGetSector"/> and says what it does with a face that belongs to none.</remarks>
public readonly record struct FaceId : IComparable<FaceId>
{
    private readonly SectorFaceIdentity _sectorFace;

    /// <summary>Initializes a new instance of the <see cref="FaceId"/> struct for a face of a sector.</summary>
    /// <param name="sectorFace">The sector and its face.</param>
    public FaceId(SectorFaceIdentity sectorFace)
        => _sectorFace = sectorFace;

    /// <summary>Initializes a new instance of the <see cref="FaceId"/> struct for a face of a sector.</summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="face">The face of the sector.</param>
    public FaceId(int x, int z, SectorFace face)
        : this(new SectorFaceIdentity(x, z, face))
    { }

    /// <summary>Gets the sector that the face belongs to, and which of its faces it is.</summary>
    /// <param name="sectorFace">The sector and its face.</param>
    /// <returns><see langword="true"/> when the face belongs to a sector.</returns>
    public bool TryGetSector(out SectorFaceIdentity sectorFace)
    {
        sectorFace = _sectorFace;
        return true;
    }

    /// <inheritdoc/>
    public int CompareTo(FaceId other)
        => _sectorFace.CompareTo(other._sectorFace);

    /// <inheritdoc/>
    public override string ToString()
        => $"{_sectorFace.Face} of sector ({_sectorFace.Position.X}, {_sectorFace.Position.Y})";
}
