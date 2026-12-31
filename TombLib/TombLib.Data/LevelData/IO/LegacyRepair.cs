using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.IO;

internal static class LegacyRepair
{
    public static void SwapFacesWhereApplicable(IEnumerable<Room> rooms, bool doFloor, bool doCeiling)
    {
        foreach (Room room in rooms)
            for (int x = room.LocalArea.X0; x <= room.LocalArea.X1; x++)
                for (int z = room.LocalArea.Y0; z <= room.LocalArea.Y1; z++)
                {
                    if (doFloor)
                    {
                        SwapFloor2FacesWhereApplicable(room, x, z);
                        SwapDiagonalFloor2FacesWhereApplicable(room, x, z);
                    }

                    if (doCeiling)
                    {
                        SwapCeiling2FacesWhereApplicable(room, x, z);
                        SwapDiagonalCeiling2FacesWhereApplicable(room, x, z);
                    }
                }
    }

#nullable enable
    /// <summary>
    /// Sets the offsets of ghost blocks on diagonal walls to zero when the file is from a version where they have no effect, so that the level plays as it does there. The ghost blocks stay,
    /// the drawn sectors are not touched.
    /// </summary>
    /// <param name="rooms">The loaded rooms.</param>
    /// <param name="current">The ghost blocks that the file marks as acting on a diagonal wall; they keep their offsets.</param>
    /// <returns>A message for the user that names the rooms and sectors, or <see langword="null"/> when there was nothing to do.</returns>
    public static string? ResetGhostBlocksOnDiagonalWalls(IEnumerable<Room> rooms, IReadOnlySet<GhostBlockInstance> current)
    {
        var places = new List<string>();

        foreach (Room room in rooms)
        {
            GhostBlockInstance[] reset = [.. room.GhostBlocks.Where(ghostBlock => ghostBlock.HasOffsets && ghostBlock.Sector.IsDiagonalWall && !current.Contains(ghostBlock))];

            if (reset.Length == 0)
                continue;

            foreach (GhostBlockInstance ghostBlock in reset)
            {
                ghostBlock.Floor = default;
                ghostBlock.Ceiling = default;
            }

            places.Add(room + " " + string.Join(" ", reset.Select(ghostBlock => $"[{ghostBlock.SectorPosition.X}, {ghostBlock.SectorPosition.Y}]")));
        }

        if (places.Count == 0)
            return null;

        // An older version that saves a level of a newer one leaves the mark of these ghost blocks out, so the text holds for offsets that never had an effect and for offsets that had one.
        return "The version of Tomb Editor that saved these rooms ignored ghost blocks on diagonal walls; now they move the floor and ceiling in front of the wall. " +
            "The offsets of these ghost blocks were therefore set to zero:\n" + string.Join("\n", places);
    }
#nullable restore

    /// <summary>
    /// This method swaps vertical floor faces, which were affected by the legacy RoomEdit face priority bug, since it has been fixed with the new code of the room geometry.
    /// </summary>
    private static void SwapFloor2FacesWhereApplicable(Room room, int x, int z)
    {
        Sector sector = room.GetSectorTry(x, z);

        if (sector is null)
            return;

        SectorSplit split = sector.ExtraFloorSplits.FirstOrDefault();

        if (split is null)
            return;

        RoomSectorPair
            xn = room.GetSectorTryThroughPortal(x - 1, z),
            xp = room.GetSectorTryThroughPortal(x + 1, z),
            zn = room.GetSectorTryThroughPortal(x, z - 1),
            zp = room.GetSectorTryThroughPortal(x, z + 1);

        if (xn.Sector is not null)
        {
            if (split.XnZn > xn.Sector.Ceiling.XpZn || split.XnZp > xn.Sector.Ceiling.XpZp)
                sector.SetFaceTexture(SectorFace.Wall_NegativeX_Floor2, sector.GetFaceTexture(SectorFace.Wall_NegativeX_QA));
        }

        if (xp.Sector is not null)
        {
            if (split.XpZn > xp.Sector.Ceiling.XnZn || split.XpZp > xp.Sector.Ceiling.XnZp)
                sector.SetFaceTexture(SectorFace.Wall_PositiveX_Floor2, sector.GetFaceTexture(SectorFace.Wall_PositiveX_QA));
        }

        if (zn.Sector is not null)
        {
            if (split.XnZn > zn.Sector.Ceiling.XnZp || split.XpZn > zn.Sector.Ceiling.XpZp)
                sector.SetFaceTexture(SectorFace.Wall_NegativeZ_Floor2, sector.GetFaceTexture(SectorFace.Wall_NegativeZ_QA));
        }

        if (zp.Sector is not null)
        {
            if (split.XnZp > zp.Sector.Ceiling.XnZn || split.XpZp > zp.Sector.Ceiling.XpZn)
                sector.SetFaceTexture(SectorFace.Wall_PositiveZ_Floor2, sector.GetFaceTexture(SectorFace.Wall_PositiveZ_QA));
        }
    }

    /// <summary>
    /// This method swaps vertical ceiling faces, which were affected by the legacy RoomEdit face priority bug, since it has been fixed with the new code of the room geometry.
    /// </summary>
    private static void SwapCeiling2FacesWhereApplicable(Room room, int x, int z)
    {
        Sector sector = room.GetSectorTry(x, z);

        if (sector is null)
            return;

        SectorSplit split = sector.ExtraCeilingSplits.FirstOrDefault();

        if (split is null)
            return;

        RoomSectorPair
            xn = room.GetSectorTryThroughPortal(x - 1, z),
            xp = room.GetSectorTryThroughPortal(x + 1, z),
            zn = room.GetSectorTryThroughPortal(x, z - 1),
            zp = room.GetSectorTryThroughPortal(x, z + 1);

        if (xn.Sector is not null)
        {
            if (split.XnZn < xn.Sector.Floor.XpZn || split.XnZp < xn.Sector.Floor.XpZp)
                sector.SetFaceTexture(SectorFace.Wall_NegativeX_Ceiling2, sector.GetFaceTexture(SectorFace.Wall_NegativeX_WS));
        }

        if (xp.Sector is not null)
        {
            if (split.XpZn < xp.Sector.Floor.XnZn || split.XpZp < xp.Sector.Floor.XnZp)
                sector.SetFaceTexture(SectorFace.Wall_PositiveX_Ceiling2, sector.GetFaceTexture(SectorFace.Wall_PositiveX_WS));
        }

        if (zn.Sector is not null)
        {
            if (split.XnZn < zn.Sector.Floor.XnZp || split.XpZn < zn.Sector.Floor.XpZp)
                sector.SetFaceTexture(SectorFace.Wall_NegativeZ_Ceiling2, sector.GetFaceTexture(SectorFace.Wall_NegativeZ_WS));
        }

        if (zp.Sector is not null)
        {
            if (split.XnZp < zp.Sector.Floor.XnZn || split.XpZp < zp.Sector.Floor.XpZn)
                sector.SetFaceTexture(SectorFace.Wall_PositiveZ_Ceiling2, sector.GetFaceTexture(SectorFace.Wall_PositiveZ_WS));
        }
    }

    private static void SwapDiagonalFloor2FacesWhereApplicable(Room room, int x, int z)
    {
        Sector localSector = room.GetSectorTry(x, z),
            probingSector = localSector;

        if (localSector is null)
            return;

        if (localSector.WallPortal is not null)
        {
            RoomSectorPair pair = room.GetSectorTryThroughPortal(x, z);

            if (pair.Room != room && pair.Sector is not null)
                probingSector = pair.Sector;
        }

        if (probingSector.Floor.DiagonalSplit is DiagonalSplit.None)
            return;

        SectorSplit split = localSector.ExtraFloorSplits.FirstOrDefault();

        if (split is null)
            return;

        TextureArea
            qaPositiveZ = localSector.GetFaceTexture(SectorFace.Wall_PositiveZ_QA),
            qaNegativeZ = localSector.GetFaceTexture(SectorFace.Wall_NegativeZ_QA),
            qaNegativeX = localSector.GetFaceTexture(SectorFace.Wall_NegativeX_QA),
            qaPositiveX = localSector.GetFaceTexture(SectorFace.Wall_PositiveX_QA);

        switch (probingSector.Floor.DiagonalSplit)
        {
            case DiagonalSplit.XnZp:
                if (split.XnZn > localSector.Floor.XpZn)
                    localSector.SetFaceTexture(SectorFace.Wall_NegativeZ_Floor2, qaNegativeZ);

                if (split.XpZp > localSector.Floor.XpZn)
                    localSector.SetFaceTexture(SectorFace.Wall_PositiveX_Floor2, qaPositiveX);
                break;

            case DiagonalSplit.XpZn:
                if (split.XnZn > localSector.Floor.XnZp)
                    localSector.SetFaceTexture(SectorFace.Wall_NegativeX_Floor2, qaNegativeX);

                if (split.XpZp > localSector.Floor.XnZp)
                    localSector.SetFaceTexture(SectorFace.Wall_PositiveZ_Floor2, qaPositiveZ);
                break;

            case DiagonalSplit.XpZp:
                if (split.XpZn > localSector.Floor.XnZn)
                    localSector.SetFaceTexture(SectorFace.Wall_NegativeZ_Floor2, qaNegativeZ);

                if (split.XnZp > localSector.Floor.XnZn)
                    localSector.SetFaceTexture(SectorFace.Wall_NegativeX_Floor2, qaNegativeX);
                break;

            case DiagonalSplit.XnZn:
                if (split.XnZp > localSector.Floor.XpZp)
                    localSector.SetFaceTexture(SectorFace.Wall_PositiveZ_Floor2, qaPositiveZ);

                if (split.XpZn > localSector.Floor.XpZp)
                    localSector.SetFaceTexture(SectorFace.Wall_PositiveX_Floor2, qaPositiveX);
                break;
        }
    }

    private static void SwapDiagonalCeiling2FacesWhereApplicable(Room room, int x, int z)
    {
        Sector localSector = room.GetSectorTry(x, z),
            probingSector = localSector;

        if (localSector is null)
            return;

        if (localSector.WallPortal is not null)
        {
            RoomSectorPair pair = room.GetSectorTryThroughPortal(x, z);

            if (pair.Room != room && pair.Sector is not null)
                probingSector = pair.Sector;
        }

        if (probingSector.Ceiling.DiagonalSplit is DiagonalSplit.None)
            return;

        SectorSplit split = localSector.ExtraCeilingSplits.FirstOrDefault();

        if (split is null)
            return;

        TextureArea
            wsPositiveZ = localSector.GetFaceTexture(SectorFace.Wall_PositiveZ_WS),
            wsNegativeZ = localSector.GetFaceTexture(SectorFace.Wall_NegativeZ_WS),
            wsNegativeX = localSector.GetFaceTexture(SectorFace.Wall_NegativeX_WS),
            wsPositiveX = localSector.GetFaceTexture(SectorFace.Wall_PositiveX_WS);

        switch (probingSector.Ceiling.DiagonalSplit)
        {
            case DiagonalSplit.XnZp:
                if (split.XnZn < localSector.Ceiling.XpZn)
                    localSector.SetFaceTexture(SectorFace.Wall_NegativeZ_Ceiling2, wsNegativeZ);

                if (split.XpZp < localSector.Ceiling.XpZn)
                    localSector.SetFaceTexture(SectorFace.Wall_PositiveX_Ceiling2, wsPositiveX);
                break;

            case DiagonalSplit.XpZn:
                if (split.XnZn < localSector.Ceiling.XnZp)
                    localSector.SetFaceTexture(SectorFace.Wall_NegativeX_Ceiling2, wsNegativeX);

                if (split.XpZp < localSector.Ceiling.XnZp)
                    localSector.SetFaceTexture(SectorFace.Wall_PositiveZ_Ceiling2, wsPositiveZ);
                break;

            case DiagonalSplit.XpZp:
                if (split.XpZn < localSector.Ceiling.XnZn)
                    localSector.SetFaceTexture(SectorFace.Wall_NegativeZ_Ceiling2, wsNegativeZ);

                if (split.XnZp < localSector.Ceiling.XnZn)
                    localSector.SetFaceTexture(SectorFace.Wall_NegativeX_Ceiling2, wsNegativeX);
                break;

            case DiagonalSplit.XnZn:
                if (split.XnZp < localSector.Ceiling.XpZp)
                    localSector.SetFaceTexture(SectorFace.Wall_PositiveZ_Ceiling2, wsPositiveZ);

                if (split.XpZn < localSector.Ceiling.XpZp)
                    localSector.SetFaceTexture(SectorFace.Wall_PositiveX_Ceiling2, wsPositiveX);
                break;
        }
    }
}
