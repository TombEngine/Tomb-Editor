#nullable enable

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The ids of the cores of the Level files group: new, open and save of the <c>.prj2</c> level of the editor, without a dialog. The interactive ids of the menu (<c>NewLevel</c>, <c>OpenLevel</c>,
/// <c>SaveLevel</c> and <c>SaveLevelAs</c>) are not here: they stay the ids of the menu, the toolbar and the keys, and they run the same cores after their dialogs.
/// </summary>
public static class LevelFileCommandIds
{
    /// <summary>Replaces the level with a new level of one room (<see cref="NewLevelArguments"/>, answering <see cref="LevelFileResult"/>).</summary>
    public const string New = "level.new";

    /// <summary>Replaces the level with a level read from a <c>.prj2</c> file (<see cref="OpenLevelArguments"/>, answering <see cref="LevelFileResult"/>).</summary>
    public const string Open = "level.open";

    /// <summary>Writes the level to its file, or to another <c>.prj2</c> file that becomes its file (<see cref="SaveLevelArguments"/>, answering <see cref="LevelFileResult"/>).</summary>
    public const string Save = "level.save";
}
