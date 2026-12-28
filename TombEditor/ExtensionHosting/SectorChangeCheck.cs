#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the changes of sectors, and makes the shapes that they get, away from the level.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="textures">Checks the textures.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class SectorChangeCheck(LevelSession session, FaceTextureCheck textures, LevelEditRefusals refusals)
{
    /// <summary>Checks a change. The level does not change.</summary>
    /// <param name="change">The change.</param>
    /// <param name="room">The room.</param>
    /// <param name="resized">The room as it is after the edit but for the changes of sectors: a copy when it gets another size, and otherwise the room itself.</param>
    /// <param name="files">The textures of the level, which all changes of an edit share.</param>
    /// <returns>What to do.</returns>
    /// <exception cref="LevelEditRefusedException">The change is not possible.</exception>
    public SectorChangePlan Check(ChangeSector change, Room room, Room resized, LevelTextures files)
    {
        if (resized.CoordinateInvalid(change.X, change.Z))
            throw refusals.Create("SectorOutside", resized.NumXSectors, resized.NumZSectors);

        Sector sector = resized.Sectors[change.X, change.Z];
        Sector shape = CreateShape(change, sector);
        List<FaceTexturePlan> faces = change.Textures is null ? [] : textures.Check(change.Textures, resized, new VectorInt2(change.X, change.Z), files);

        return new SectorChangePlan(room, new VectorInt2(change.X, change.Z), shape.HasSameShape(sector) ? null : shape, faces);
    }

    private Sector CreateShape(ChangeSector change, Sector sector)
    {
        var shape = new Sector(0, 0);

        shape.CopyShapeFrom(sector);
        new SectorShapeChange(shape, refusals).Apply(change);

        if (change.Flags is { } flags)
        {
            CheckFlags(flags & ~SectorShapes.GetFlags(sector));
            SectorShapes.SetFlags(shape, flags);
        }

        return shape;
    }

    private void CheckFlags(LevelSectorFlags added)
    {
        SectorRules rules = session.Level.Settings.Engine.Sectors;

        (LevelSectorFlags Flags, bool IsKnown)[] known =
        [
            (LevelSectorFlags.Box | LevelSectorFlags.Death | LevelSectorFlags.NotWalkable | LevelSectorFlags.SolidFloor, true),
            (LevelSectorFlags.MonkeySwing, rules.HasMonkeySwing),
            (LevelSectorFlags.ClimbNorth | LevelSectorFlags.ClimbEast | LevelSectorFlags.ClimbSouth | LevelSectorFlags.ClimbWest, rules.HasClimbing),
            (LevelSectorFlags.Beetle, rules.HasBeetle),
            (LevelSectorFlags.TriggerTriggerer, rules.HasTriggerTriggerer)
        ];

        LevelSectorFlags unknown = known.Where(static entry => entry.IsKnown).Aggregate(added, static (left, entry) => left & ~entry.Flags);

        if (unknown != LevelSectorFlags.None)
            throw refusals.Create("NoFlag", unknown);
    }
}
