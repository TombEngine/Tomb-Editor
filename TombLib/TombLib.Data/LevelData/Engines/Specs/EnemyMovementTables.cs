#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>
/// How the enemies of each engine move, by slot. The tables follow the sources of the engines, whose versions and lines docs/pathfinding.md names: the limits that an engine gives to the search of an
/// enemy, and the control routine of the enemy, which can change them or go without the search. Enemies that move alike stand together.
/// </summary>
/// <remarks>
/// A slot that a source does not settle is left out, because a wrong entry looks as convincing as a right one. Not here either: the slots that only hold another model of an enemy, and objects that
/// are no enemies.
/// </remarks>
internal static partial class EnemyMovementTables
{
    private const int Click = Level.FullClickHeight;
    private const int Sector = 4 * Click;

    // The step and the drop of the enemies that fly or swim.
    private const int AnyHeight = 20 * Sector;

    /// <summary>Gets the table of an engine whose enemies are not known.</summary>
    public static IReadOnlyDictionary<uint, EnemyMovement> None { get; } = Table();

    private static EnemyMovement WithoutBoxes => new(Limits: null);

    // Adding a slot a second time throws, so no slot is in two groups.
    private static IReadOnlyDictionary<uint, EnemyMovement> Table(params (EnemyMovement Movement, uint[] Slots)[] groups)
    {
        var movements = new Dictionary<uint, EnemyMovement>();

        foreach ((EnemyMovement movement, uint[] slots) in groups)
        {
            foreach (uint slot in slots)
                movements.Add(slot, movement);
        }

        return movements;
    }

    private static EnemyMovement Always(EnemyLimits limits)
        => new(limits);

    private static EnemyMovement Varies(EnemyLimits? limits)
        => new(limits) { Varies = true };
}
