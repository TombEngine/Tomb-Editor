#nullable enable

using System;
using TombLib.LevelData;

namespace WadTool.Services;

/// <summary>
/// Runs an editor of the animated texture sets and marks the destination wad unsaved when the editor changed them. The editors write the sets in place and say nothing of what they changed,
/// and no undo step holds the sets (DECISIONS-SUITE G.22), so the mark is the only record that they have to be saved.
/// </summary>
internal static class AnimatedTextureChanges
{
    /// <summary>Runs the editor and marks the wad unsaved when the sets differ afterwards.</summary>
    /// <param name="tool">The tool object whose destination wad holds the sets.</param>
    /// <param name="editor">The editor, which returns when its window is closed.</param>
    /// <returns><see langword="true"/> when the sets changed.</returns>
    public static bool Run(WadToolClass tool, Action editor)
    {
        if (tool.DestinationWad is not { } wad)
        {
            editor();

            return false;
        }

        var before = wad.AnimatedTextureSets.ConvertAll(static set => set.Clone());

        editor();

        if (tool.DestinationWad is not { } after || AnimatedTextureSet.AreSame(before, after.AnimatedTextureSets))
            return false;

        tool.ToggleUnsavedChanges();

        return true;
    }
}
