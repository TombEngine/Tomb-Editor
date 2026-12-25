#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.LevelInfo;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelFiles;

/// <summary>The arguments of <c>level.new</c>.</summary>
/// <param name="GameVersion">The game version of the new level, or <see langword="null"/> for the default of the options of the editor.</param>
/// <param name="DiscardUnsavedChanges">Whether to drop the unsaved changes of the level.</param>
public sealed record NewLevelArguments(
    [property: Description("The game version of the new level, with the names that level.summary answers as its engine: tR1 to tR5 (the classic games), tR1X to tR3X (TRX), trng (TRNG), trngce (TRNG Community Edition, which has every feature that this list calls TRNG) or tombEngine. Without it the default game version of the options of the editor.")] TRVersion.Game? GameVersion = null,
    [property: Description("Whether to drop the unsaved changes of the level. Without it the command is refused while the level has unsaved changes. Ask the user first: save the level with level.save, or give this only after the user agreed to lose the changes.")] bool DiscardUnsavedChanges = false);

/// <summary>The arguments of <c>level.open</c>.</summary>
/// <param name="Path">The level file to open.</param>
/// <param name="DiscardUnsavedChanges">Whether to drop the unsaved changes of the level that the file replaces.</param>
public sealed record OpenLevelArguments(
    [property: Description("The full path of the Tomb Editor level file (.prj2) to open.")] string Path,
    [property: Description("Whether to drop the unsaved changes of the level that the file replaces. Without it the command is refused while the level has unsaved changes. Ask the user first: save the level with level.save, or give this only after the user agreed to lose the changes.")] bool DiscardUnsavedChanges = false);

/// <summary>The arguments of <c>level.import</c>.</summary>
/// <param name="Path">The old level file to import.</param>
/// <param name="DiscardUnsavedChanges">Whether to drop the unsaved changes of the level that the import replaces.</param>
public sealed record ImportLevelArguments(
    [property: Description("The full path of the level file of the original level editor (.prj) to import. Its texture, wad and sounds are looked for around it.")] string Path,
    [property: Description("Whether to drop the unsaved changes of the level that the import replaces. Without it the command is refused while the level has unsaved changes. Ask the user first: save the level with level.save, or give this only after the user agreed to lose the changes.")] bool DiscardUnsavedChanges = false);

/// <summary>The arguments of <c>level.save</c>.</summary>
/// <param name="Path">The file to write, or <see langword="null"/> for the file of the level.</param>
/// <param name="Overwrite">Whether to replace an existing file other than the file of the level.</param>
/// <param name="ReplaceChangedFile">Whether to replace the file of the level when something else wrote it.</param>
public sealed record SaveLevelArguments(
    [property: Description("The full path of the .prj2 file to write (save as): the level takes it as its file. Without it the level is saved to its own file; a level that was never saved needs a path.")] string? Path = null,
    [property: Description("Whether to replace an existing file that is not the file of the level. Without it such a file refuses the command.")] bool Overwrite = false,
    [property: Description("Whether to replace the file of the level although something else (the user in another program, another agent or a restored backup) wrote it since the level was opened or saved. Without it such a file refuses the command. Ask the user first: what the file holds is lost.")] bool ReplaceChangedFile = false);

/// <summary>What <c>level.new</c>, <c>level.open</c>, <c>level.import</c> and <c>level.save</c> answer.</summary>
/// <param name="Level">The level after the command.</param>
/// <param name="Warnings">The warnings of the command.</param>
public sealed record LevelFileResult(
    [property: Description("The level after the command, as level.summary answers it; its paths give the level file.")] LevelSummaryResult Level,
    [property: Description("Warnings of the command, for example a level of a newer version of Tomb Editor whose unknown data was dropped on load, which level.save refuses to write, or a file of an imported level that was not found; empty when there are none.")] IReadOnlyList<string> Warnings);
