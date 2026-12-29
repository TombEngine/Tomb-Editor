using System.Collections.Generic;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Gives the faces that added faces belong to (<see cref="AddedFaceTarget"/>) the names that extensions use, and finds the faces of a name. Both need the sector, because a half has the name of a corner.
/// </summary>
public static class AddedFaceNames
{
    /// <summary>Gets the name of a face.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="target">The face.</param>
    /// <returns>The name. A half of a surface that has no diagonal step at the moment has the name of the whole.</returns>
    public static LevelFace GetName(Sector sector, AddedFaceTarget target)
    {
        if (target.IsWall)
            return SectorFaces.GetWallName(target.Face);

        bool isFloor = target.Face == SectorFace.Floor;
        DiagonalSplit split = GetSplit(sector, isFloor);

        if (target.Half is not { } half || split == DiagonalSplit.None)
            return isFloor ? LevelFace.Floor : LevelFace.Ceiling;

        SectorCorner corner = GetCorner(split, half);

        return isFloor ? LevelFace.FloorHalf(corner) : LevelFace.CeilingHalf(corner);
    }

    /// <summary>Finds the faces that have a name, whether they are drawn or not.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="name">The name.</param>
    /// <returns>The faces. The first one is the one that new faces can belong to.</returns>
    public static IReadOnlyList<AddedFaceTarget> Find(Sector sector, LevelFace name)
    {
        if (name.Kind == LevelFaceKind.Wall)
            return SectorFaces.FindWall(name) is { } wall ? [new AddedFaceTarget(wall)] : [];

        SectorFace face = name.Kind == LevelFaceKind.Floor ? SectorFace.Floor : SectorFace.Ceiling;
        DiagonalSplit split = GetSplit(sector, name.Kind == LevelFaceKind.Floor);

        if (name.Half == SectorCorner.None)
        {
            return split == DiagonalSplit.None
                ? [new AddedFaceTarget(face), new AddedFaceTarget(face, SurfaceHalf.Main), new AddedFaceTarget(face, SurfaceHalf.Step)]
                : [new AddedFaceTarget(face)];
        }

        if (split == DiagonalSplit.None)
            return [];

        foreach (SurfaceHalf half in (SurfaceHalf[])[SurfaceHalf.Main, SurfaceHalf.Step])
        {
            if (GetCorner(split, half) == name.Half)
                return [new AddedFaceTarget(face, half)];
        }

        return [];
    }

    /// <summary>Tells whether a surface has a diagonal step, so that added faces belong to one of its halves.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="name">The name of a floor or a ceiling.</param>
    /// <returns><see langword="true"/> when it has.</returns>
    public static bool HasHalves(Sector sector, LevelFace name)
        => name.Kind != LevelFaceKind.Wall && GetSplit(sector, name.Kind == LevelFaceKind.Floor) != DiagonalSplit.None;

    private static DiagonalSplit GetSplit(Sector sector, bool isFloor)
        => (isFloor ? sector.Floor : sector.Ceiling).DiagonalSplit;

    // Both count the corners from the north-west clockwise, the names after none.
    private static SectorCorner GetCorner(DiagonalSplit split, SurfaceHalf half)
        => (SectorCorner)((int)split.GetOwnCorner(half) + 1);
}
