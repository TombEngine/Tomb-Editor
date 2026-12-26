#nullable enable

using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The cores of the Level files group: what <c>level.new</c>, <c>level.open</c>, <c>level.import</c> and <c>level.save</c> run for an agent. They never ask: what the menu commands ask (the unsaved changes, the
/// file) is an argument, and a run that would need another answer is refused and changes nothing.
/// </summary>
/// <remarks>
/// <para>
/// A new, opened or imported level replaces the level of the user, which ends its undo history, as New, Open and Import of the menu do. The unsaved changes of the level are the work that the user would lose,
/// so all three refuse while there are any unless the caller says to drop them; a level of a newer version of the editor (read-only, it cannot be saved) has nothing to save and is replaced
/// as the menu replaces it, without asking.
/// </para>
/// <para>
/// An argument that names a file that cannot be used throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>; a state that refuses the command (unsaved changes, a changed file, a
/// read-only level, a level of an old sound system) throws <see cref="CommandRefusedException"/>; a file that cannot be read or written throws the error of the file.
/// </para>
/// </remarks>
public interface ILevelFileServices
{
    /// <summary>Replaces the level with a new level of one room.</summary>
    /// <param name="gameVersion">The game version of the new level, or <see langword="null"/> for the default of the options.</param>
    /// <param name="discardUnsavedChanges">Whether the unsaved changes of the level may be dropped.</param>
    void CreateNew(TRVersion.Game? gameVersion, bool discardUnsavedChanges);

    /// <summary>Replaces the level with a level read from a file.</summary>
    /// <param name="path">The full path of the <c>.prj2</c> file.</param>
    /// <param name="discardUnsavedChanges">Whether the unsaved changes of the level may be dropped.</param>
    /// <returns>The warnings of the load; empty when there are none.</returns>
    IReadOnlyList<string> Open(string? path, bool discardUnsavedChanges);

    /// <summary>
    /// Replaces the level with a level of the original level editor, with the import settings of the options. The level belongs to a <c>.prj2</c> file of the same name beside the old file,
    /// which only a save writes.
    /// </summary>
    /// <param name="path">The full path of the <c>.prj</c> file.</param>
    /// <param name="discardUnsavedChanges">Whether the unsaved changes of the level may be dropped.</param>
    /// <returns>The warnings of the import, a texture, wad or sound file that was not found among them; empty when there are none.</returns>
    IReadOnlyList<string> Import(string? path, bool discardUnsavedChanges);

    /// <summary>Writes the level to its file, or to another file that becomes its file.</summary>
    /// <param name="path">The full path of the <c>.prj2</c> file, or <see langword="null"/> for the file of the level.</param>
    /// <param name="overwrite">Whether an existing file other than the file of the level may be replaced.</param>
    /// <param name="replaceChangedFile">Whether the file of the level may be replaced when something else wrote it since the level was opened or saved. Save of the menu replaces it always.</param>
    void Save(string? path, bool overwrite, bool replaceChangedFile);
}
