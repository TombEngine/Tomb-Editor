#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the placed static meshes for what their wad says about them: one that reaches further from its origin than the level file holds (<see cref="ObjectReach"/>), and a large one that
/// nothing collides with (<see cref="WalkThroughStatics"/>), the largest first. Each static mesh is one finding, at the first place where it stands.
/// </summary>
public sealed class StaticMeshCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "statics";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Static meshes: placed ones that reach more than 32767 units from their origin, which the level file cannot hold, and large solid ones without a collision box where Lara walks.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        LevelSettings settings = level.Settings;

        var placed = level.ExistingRooms
            .SelectMany(static room => room.Objects.OfType<StaticInstance>())
            .GroupBy(static instance => instance.WadObjectId)
            .Select(group => (Static: settings.WadTryGetStatic(group.Key), Instances: group.ToList()))
            .Where(static entry => entry.Static is not null)
            .ToList();

        foreach ((WadStatic wadStatic, List<StaticInstance> instances) in placed)
        {
            if (ObjectReach.ProblemOf(wadStatic, settings.Engine) is { } problem)
            {
                yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, instances[0].Room, instances[0].SectorPosition,
                    $"The static mesh {instances[0].ItemType} reaches too far from its origin. {problem}",
                    "Import the mesh with its origin nearer to it, or split it into several static meshes. " + ObjectReach.SplitAdvice);
            }
        }

        var walkThrough = new WalkThroughStatics(level);

        var passable = placed
            .Where(static entry => !WalkThroughStatics.HasCollision(entry.Static))
            .Select(static entry => (entry.Static, entry.Instances, Volume: WalkThroughStatics.VolumeOf(entry.Static.Mesh)))
            .OrderByDescending(static entry => entry.Volume);

        foreach ((WadStatic wadStatic, List<StaticInstance> instances, float volume) in passable)
        {
            StaticInstance? found = instances.Find(instance
                => volume * instance.Scale * instance.Scale * instance.Scale >= WalkThroughStatics.LeastVolume && walkThrough.IsInTheWay(instance, wadStatic.Mesh));

            if (found is null)
                continue;

            Vector3 size = wadStatic.Mesh.CalculateBoundingBox().Size * found.Scale;
            string mesh = string.IsNullOrEmpty(wadStatic.Mesh.Name) ? string.Empty : $" ({wadStatic.Mesh.Name})";

            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, found.Room, found.SectorPosition,
                $"Lara walks through the static mesh {found.ItemType}{mesh}, {size.X:0} x {size.Y:0} x {size.Z:0} units large: it has no collision box.",
                "Give it a collision box in WadTool, unless she is meant to walk through it.");
        }
    }
}
