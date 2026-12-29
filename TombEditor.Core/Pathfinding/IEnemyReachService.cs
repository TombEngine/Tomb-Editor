namespace TombEditor.Pathfinding;

/// <summary>
/// Shows where the enemies of the level of one level session can get to. The picture belongs to the single enemy that was selected last and stays while anything else is selected. It is only made
/// while <see cref="Settings.ViewportSettings.ShowEnemyReach"/> is on.
/// </summary>
public interface IEnemyReachService
{
    /// <summary>
    /// Gets the picture. It is replaced on the UI thread, and <see cref="EnemyReachChangedMessage"/> tells of each new one. After an edit it stays, marked as outdated, until the boxes are built
    /// again.
    /// </summary>
    EnemyReachPicture Current { get; }
}
