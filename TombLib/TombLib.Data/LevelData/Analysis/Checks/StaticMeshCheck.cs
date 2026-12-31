#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the placed static meshes for what their wad says about them: one that reaches further from its origin than the level file holds (<see cref="ObjectReach"/>), one in a slot
/// that the game has no place for (<see cref="StaticSlots"/>), and a large one that nothing collides with (<see cref="WalkThroughStatics"/>), the largest first, as an information, since a light beam or a bush is meant so. Each static mesh is one finding, at the first place where it stands. Those in such a slot that are not placed are one finding of the level.
/// </summary>
public sealed class StaticMeshCheck : ILevelCheck
{
    private static readonly FindingFormat s_tooFar = new("Statics.TooFar", "The static mesh {0} reaches too far from its origin. {1}");
    private static readonly FindingFormat s_splitIt = new("Statics.SplitIt", "Import the mesh with its origin nearer to it, or split it into several static meshes. " + ObjectReach.SplitAdvice);
    private static readonly FindingFormat s_noCollision = new("Statics.NoCollision", "Lara walks through the static mesh {0}, {1:0} x {2:0} x {3:0} units large: it has no collision box.");
    private static readonly FindingFormat s_giveBox = new("Statics.GiveBox", "Give it a collision box in WadTool, unless she is meant to walk through it.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "statics";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Statics.Name", "Static meshes");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Statics.Description",
        "Looks for static meshes that are too large for the level file or in a slot that the game does not have, and large ones that stand in the way but have no collision box.");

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
                    s_tooFar.With(instances[0].ItemType, problem), s_splitIt) { Object = instances[0], OtherRooms = OtherRoomsOf(instances) };
            }

            if (StaticSlots.ProblemOf(instances[0], settings.Engine) is { } slotProblem)
            {
                yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, instances[0].Room, instances[0].SectorPosition,
                    slotProblem, StaticSlots.AdviceFor(settings.Engine)) { Object = instances[0], OtherRooms = OtherRoomsOf(instances) };
            }
        }

        if (StaticSlots.ProblemOfUnplaced(level) is { } unplacedProblem)
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, null, null, unplacedProblem, StaticSlots.AdviceForUnplaced);

        var walkThrough = new WalkThroughStatics(level);

        var passable = placed
            .Where(static entry => !WalkThroughStatics.HasCollision(entry.Static))
            .Select(static entry => (entry.Static, entry.Instances, Volume: WalkThroughStatics.VolumeOf(entry.Static.Mesh)))
            .OrderByDescending(static entry => entry.Volume);

        foreach ((WadStatic wadStatic, List<StaticInstance> instances, float volume) in passable)
        {
            // The first one in each room is enough, since looking at a large mesh takes time.
            List<StaticInstance> inTheWay = [.. instances.GroupBy(static instance => instance.Room).Select(inRoom => inRoom.FirstOrDefault(IsInTheWay)).OfType<StaticInstance>()];

            if (inTheWay is not [StaticInstance found, ..])
                continue;

            Vector3 size = wadStatic.Mesh.CalculateBoundingBox().Size * found.Scale;
            string name = string.IsNullOrEmpty(wadStatic.Mesh.Name) ? found.ItemType.ToString() : $"{found.ItemType} ({wadStatic.Mesh.Name})";

            yield return new LevelFinding(CheckId, LevelFindingSeverity.Information, found.Room, found.SectorPosition,
                s_noCollision.With(name, size.X, size.Y, size.Z), s_giveBox) { Object = found, OtherRooms = OtherRoomsOf(inTheWay) };

            bool IsInTheWay(StaticInstance instance)
                => volume * instance.Scale * instance.Scale * instance.Scale >= WalkThroughStatics.LeastVolume && walkThrough.IsInTheWay(instance, wadStatic.Mesh);
        }
    }

    private static IReadOnlyList<Room> OtherRoomsOf(IEnumerable<StaticInstance> instances)
        => [.. instances.Select(static instance => instance.Room).Distinct().Skip(1)];
}
