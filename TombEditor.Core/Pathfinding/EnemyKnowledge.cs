using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad.Catalog;

namespace TombEditor.Pathfinding;

/// <summary>What the editor knows of how a moveable finds its way.</summary>
public enum EnemyKnowledge
{
    /// <summary>It is no enemy.</summary>
    NoEnemy,

    /// <summary>It is an enemy whose movement no source settles, or a slot that the catalog of the engine does not name.</summary>
    NotKnown,

    /// <summary>It is an enemy whose movement the table of its engine has (<see cref="EnemyRules.Movements"/>).</summary>
    Known
}

/// <summary>Tells which objects are enemies.</summary>
public static class EnemyKnowledgeExtensions
{
    /// <summary>Gets what is known of how a moveable finds its way in the engine of a level.</summary>
    /// <param name="enemy">The moveable.</param>
    /// <param name="level">The level, whose game version is asked.</param>
    /// <returns>What is known, and how it moves when that is known.</returns>
    public static (EnemyKnowledge Knowledge, EnemyMovement? Movement) GetEnemyMovement(this MoveableInstance enemy, Level level)
    {
        uint slot = enemy.WadObjectId.TypeId;
        EnemyRules rules = level.Settings.Engine.Enemies;

        if (rules.Movements.TryGetValue(slot, out EnemyMovement? movement))
            return (EnemyKnowledge.Known, movement);

        bool isNotKnown = rules.EnemiesNotKnown.Contains(slot) || !TrCatalog.GetAllMoveables(level.Settings.GameVersion).ContainsKey(slot);
        return (isNotKnown ? EnemyKnowledge.NotKnown : EnemyKnowledge.NoEnemy, null);
    }
}
