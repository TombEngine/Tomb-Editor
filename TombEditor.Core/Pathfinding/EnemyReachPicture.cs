using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;

namespace TombEditor.Pathfinding;

/// <summary>What the 3D view shows of where the last selected enemy of a level can get to. A picture never changes; the service puts a new one in its place.</summary>
public sealed record EnemyReachPicture
{
    /// <summary>Gets the picture while the switch is off.</summary>
    public static EnemyReachPicture Off { get; } = new();

    /// <summary>Gets what it shows.</summary>
    public EnemyReachState State { get; init; }

    /// <summary>Gets the enemy, or <see langword="null"/> while there is none.</summary>
    public MoveableInstance? Enemy { get; init; }

    /// <summary>Gets how the enemy moves, or <see langword="null"/> while there is none or its movement is not known.</summary>
    public EnemyMovement? Movement { get; init; }

    /// <summary>Gets the game version of the level when the picture was made.</summary>
    public TRVersion.Game GameVersion { get; init; }

    /// <summary>Gets a value indicating whether it shows the level with the flip maps on.</summary>
    public bool IsFlipped { get; init; }

    /// <summary>Gets a value indicating whether the level or the enemy has changed since, so a new picture is on its way.</summary>
    public bool IsOutdated { get; init; }

    /// <summary>Gets a value indicating whether the level has more links between boxes than its engine allows. Some are missing then, as in the game.</summary>
    public bool MissesLinks { get; init; }

    /// <summary>Gets the floor that the enemy can get to; it is empty in every state but <see cref="EnemyReachState.Shown"/>.</summary>
    public EnemyReachFloor Floor { get; init; } = EnemyReachFloor.Empty;

    /// <summary>Gets the boxes that <see cref="Floor"/> was made from.</summary>
    internal PathfindingPreview? Preview { get; init; }

    /// <summary>Gets which of the boxes the enemy gets to.</summary>
    internal EnemyReachArea? Area { get; init; }
}
