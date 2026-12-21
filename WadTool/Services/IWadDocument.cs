#nullable enable

using TombLib.LevelData;
using TombLib.Wad;

namespace WadTool.Services;

/// <summary>What the commands of WadTool read of the open wads: the two wads, the reference level and whether the destination has changes that are not saved.</summary>
/// <remarks>
/// It reads the workspace and the reference level when it is asked (<see cref="WadWorkspaceDocument"/>), so a command does not depend on the sessions. The changes are announced on the
/// messenger by the services that own them.
/// </remarks>
public interface IWadDocument
{
    /// <summary>Gets the wad that is edited, or <see langword="null"/> when none is open.</summary>
    Wad2? DestinationWad { get; }

    /// <summary>Gets the wad that objects are copied from, or <see langword="null"/> when none is open.</summary>
    Wad2? SourceWad { get; }

    /// <summary>Gets the level that gives the reference objects, or <see langword="null"/> when none is loaded.</summary>
    Level? ReferenceLevel { get; }

    /// <summary>Gets a value indicating whether the destination has changes that are not saved; <see langword="false"/> when no destination is open.</summary>
    bool HasUnsavedChanges { get; }
}
