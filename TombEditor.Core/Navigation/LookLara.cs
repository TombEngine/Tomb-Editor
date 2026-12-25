#nullable enable

using System;
using System.Linq;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.Wad;

namespace TombEditor.Navigation;

/// <summary>
/// Stands Lara in the picture of a look, where she is not part of the level: a figure that shows how large the things around her are.
/// </summary>
/// <param name="Position">The point under her feet, in world units.</param>
/// <param name="HeadingDegrees">The direction that she looks toward, in degrees, as the heading of the camera.</param>
public readonly record struct LookLara(Vector3 Position, float HeadingDegrees)
{
    // The state of an animation in which she stands still, the same in every engine.
    private const uint StandingState = 2;

    // The room that she takes beside an object, from its edge to her middle.
    private const float Clearance = Level.SectorSizeUnit / 4.0f;

    /// <summary>Finds the place beside what a look shows: on the floor right of it as the camera sees it, or left of it, before it or behind it when there is a wall on that side.</summary>
    /// <param name="level">The level.</param>
    /// <param name="camera">The camera of the look, which she faces.</param>
    /// <param name="shown">What she stands beside, in world units.</param>
    /// <param name="radius">How far it reaches to its sides, in world units; 0 for a bare point.</param>
    /// <returns>The place; with no open space on any side, the shown point itself.</returns>
    public static LookLara Beside(Level level, LookCamera camera, Vector3 shown, float radius)
    {
        var space = new LevelSpace(level);
        float angle = camera.HeadingDegrees * (MathF.PI / 180.0f);
        Vector3 ahead = new(MathF.Sin(angle), 0.0f, MathF.Cos(angle));
        Vector3 right = new(ahead.Z, 0.0f, -ahead.X);

        foreach (Vector3 side in new[] { right, -right, -ahead, ahead })
        {
            // Just above the point, which often lies on a floor.
            PointProbe probe = space.Probe(shown + side * (radius + Clearance) + Vector3.UnitY);

            if (probe is { Place: PointPlace.Open, Span: { } span })
                return Facing(camera, (shown + side * (radius + Clearance)) with { Y = span.Floor });
        }

        return Facing(camera, shown);
    }

    /// <summary>Finds the place in the middle of a sector.</summary>
    /// <param name="camera">The camera of the look, which she faces.</param>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector of the room on X.</param>
    /// <param name="z">The sector of the room on Z.</param>
    /// <returns>The place, or <see langword="null"/> when the room has no such sector or its middle is in a wall.</returns>
    public static LookLara? OnSector(LookCamera camera, Room room, int x, int z)
    {
        if (x < 0 || z < 0 || x >= room.NumXSectors || z >= room.NumZSectors)
            return null;

        var cell = new RoomCell(room, x, z);

        if (cell.IsSolidAt(0.5f, 0.5f))
            return null;

        return Facing(camera, new Vector3(room.WorldPos.X + (x + 0.5f) * Level.SectorSizeUnit, cell.FloorAt(0.5f, 0.5f), room.WorldPos.Z + (z + 0.5f) * Level.SectorSizeUnit));
    }

    /// <summary>Gets the Lara of the wads of a level as she stands still.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>A moveable of its own with her bones and that one animation, or <see langword="null"/> when no wad has her.</returns>
    public static WadMoveable? FindStanding(LevelSettings settings)
    {
        if (settings.WadTryGetMoveable(WadMoveableId.Lara) is not { } lara)
            return null;

        var standing = new WadMoveable(lara.Id) { Skin = lara.Skin };
        WadAnimation? animation = lara.Animations.FirstOrDefault(static candidate => candidate.StateId == StandingState && candidate.KeyFrames.Count > 0)
            ?? lara.Animations.FirstOrDefault(static candidate => candidate.KeyFrames.Count > 0);

        standing.Bones.AddRange(lara.Bones);

        if (animation is not null)
            standing.Animations.Add(animation);

        return standing;
    }

    // She looks at the camera, so the picture shows her from the front.
    private static LookLara Facing(LookCamera camera, Vector3 position)
        => new(position, camera.HeadingDegrees + 180.0f);
}
