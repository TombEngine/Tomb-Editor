#nullable enable

using System;
using TombLib.LevelData;
using TombLib.Wad;

namespace WadTool.Services;

/// <summary>What the commands of WadTool read of the open wads: the two wads, the reference level and whether the destination has changes that are not saved.</summary>
/// <remarks>The tool object implements it for now, so a command does not depend on the rest of that object.</remarks>
public interface IWadDocument
{
    /// <summary>Gets the wad that is edited, or <see langword="null"/> when none is open.</summary>
    Wad2? DestinationWad { get; }

    /// <summary>Gets the wad that objects are copied from, or <see langword="null"/> when none is open.</summary>
    Wad2? SourceWad { get; }

    /// <summary>Gets the level that gives the reference objects, or <see langword="null"/> when none is loaded.</summary>
    Level? ReferenceLevel { get; }

    /// <summary>Gets a value indicating whether the destination has changes that are not saved.</summary>
    bool HasUnsavedChanges { get; }

    /// <summary>Raised for every change of the wads, the selection, the reference level and the unsaved state, on the thread of the change.</summary>
    event Action<IEditorEvent> EditorEventRaised;
}
