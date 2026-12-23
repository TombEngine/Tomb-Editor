#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace WadTool.Commands;

/// <summary>The arguments of <c>wad.new</c>.</summary>
/// <param name="GameVersion">The game version of the new wad.</param>
/// <param name="DiscardUnsavedChanges">Whether to drop the unsaved changes of the destination wad.</param>
public sealed record NewWadArguments(
    [property: Description("The game version of the new wad: TR1, TR2, TR3, TR4, TR5 or TombEngine.")] string GameVersion,
    [property: Description("Whether to drop the unsaved changes of the destination wad. Without it the command is refused while the destination has unsaved changes: save it with wad.save first, or ask the user.")] bool DiscardUnsavedChanges = false);

/// <summary>The arguments of <c>wad.open</c>.</summary>
/// <param name="Path">The file to open.</param>
/// <param name="Area">Where to open it: <c>destination</c> (the default) or <c>source</c>.</param>
/// <param name="DiscardUnsavedChanges">Whether to drop the unsaved changes of the destination wad when the file replaces it.</param>
public sealed record OpenWadFileArguments(
    [property: Description("The full path of the file to open: a wad2 (.wad2), a legacy wad (.wad) or a level of the classic games (.phd, .tr2, .tr4, .trc).")] string Path,
    [property: Description("Where to open it: destination (the default), the wad that the commands change and wad.save writes; or source, a wad that is only read and that object.copy copies from.")] string? Area = null,
    [property: Description("Whether to drop the unsaved changes of the destination wad when the file replaces it. Without it opening a destination is refused while it has unsaved changes. Ignored for the source.")] bool DiscardUnsavedChanges = false);

/// <summary>The arguments of <c>wad.save</c>.</summary>
/// <param name="Path">The file to write, or <see langword="null"/> for the file of the wad.</param>
/// <param name="Overwrite">Whether to replace an existing file other than the file of the wad.</param>
/// <param name="ReplaceChangedFile">Whether to replace the file of the wad when something else wrote it.</param>
public sealed record SaveWadArguments(
    [property: Description("The full path of the .wad2 file to write. Without it the destination is saved to its own file, with the .wad2 extension when it was opened from a legacy file; a new wad needs a path.")] string? Path = null,
    [property: Description("Whether to replace an existing file that is not the file of the wad. Without it such a file refuses the command.")] bool Overwrite = false,
    [property: Description("Whether to replace the file of the wad although something else (the user in another program, another agent or a restored backup) wrote it since the wad was opened or saved. Without it such a file refuses the command. Ask the user first: what the file holds is lost.")] bool ReplaceChangedFile = false);

/// <summary>What <c>wad.new</c>, <c>wad.open</c> and <c>wad.save</c> answer.</summary>
/// <param name="Wad">The wad after the command.</param>
/// <param name="Warnings">The warnings of the command; empty when there are none.</param>
public sealed record WadFileResult(
    [property: Description("The wad after the command, as wad.info answers it.")] WadSummary Wad,
    [property: Description("Warnings of the command, for example data of a newer version of WadTool that was dropped on load; empty when there are none.")] IReadOnlyList<string> Warnings);

/// <summary>What the commands that write a file answer.</summary>
/// <param name="Path">The file that was written.</param>
public sealed record FileWriteResult(
    [property: Description("The full path of the file that was written.")] string Path);
