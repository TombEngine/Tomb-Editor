#nullable enable

using TombLib.LevelData;

namespace TombEditor.Services;

/// <summary>
/// The level that the editor holds and the state that derives from it: what a command needs to read or replace the level.
/// </summary>
/// <remarks>
/// This and the other narrow interfaces of this folder are the seams that new code takes instead of the whole <see cref="Editor"/>, so that it can be
/// tested and composed without the editor. The <see cref="Editor"/> implements them all; a part moves out of it behind its interface when that part is split off.
/// </remarks>
public interface ILevelContext
{
    /// <summary>Gets or sets the level; a new level resets the selection and the undo history.</summary>
    Level Level { get; set; }

    /// <summary>Gets or sets a value that tells whether the level has changes that were not saved.</summary>
    bool HasUnsavedChanges { get; set; }

    /// <summary>Gets a value that tells whether a change of a room asks for its lighting to be computed at once (the lighting mode).</summary>
    bool ShouldRelight { get; }

    /// <summary>Gets a value that tells whether the step height of the editor applies to the level.</summary>
    bool IsPreciseGeometryAllowed { get; }

    /// <summary>Gets the height of one step of a move, a raise or a lower, in level units.</summary>
    int IncrementReference { get; }
}
