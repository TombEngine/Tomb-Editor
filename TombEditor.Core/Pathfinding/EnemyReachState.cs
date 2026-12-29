namespace TombEditor.Pathfinding;

/// <summary>What the picture of the floor that an enemy can get to shows, or why it shows nothing.</summary>
public enum EnemyReachState
{
    /// <summary>The picture is switched off.</summary>
    Off,

    /// <summary>No enemy has been selected in this level yet, or the last one is gone.</summary>
    NoEnemy,

    /// <summary>It is not known how the enemy moves.</summary>
    NotKnown,

    /// <summary>The enemy does not search the pathfinding boxes, so they do not tell where it goes.</summary>
    DoesNotUseBoxes,

    /// <summary>The boxes of the level are being built for the first time.</summary>
    Building,

    /// <summary>The level has as many boxes as its engine allows, so nothing can be told.</summary>
    BoxLimitReached,

    /// <summary>The enemy stands where no enemy can walk.</summary>
    StartsInNoBox,

    /// <summary>The floor is shown.</summary>
    Shown,

    /// <summary>The boxes could not be built; the log says why.</summary>
    Failed
}
