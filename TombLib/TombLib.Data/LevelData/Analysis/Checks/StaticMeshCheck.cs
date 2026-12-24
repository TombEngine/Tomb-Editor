#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the placed static meshes for what their wad says about them: one that reaches further from its origin than the level file holds (<see cref="ObjectReach"/>). Each static mesh is one
/// finding, at the first place where it stands.
/// </summary>
public sealed class StaticMeshCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "statics";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Static meshes: placed ones that reach more than 32767 units from their origin, which the level file cannot hold.";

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
                    "Import the mesh with its origin nearer to it, or split it into several static meshes.");
            }
        }
    }
}
