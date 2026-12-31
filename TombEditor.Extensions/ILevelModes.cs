using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// The mode and the tool that the user works with in the 3D view. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// The commands of the program switch them, such as <c>SwitchLightingMode</c> or <c>SwitchTool2</c> (<see cref="TombLib.Extensions.IProgramCommands"/>).
/// </remarks>
[Experimental(ExperimentalTypes.Tools)]
public interface ILevelModes
{
    /// <summary>Raised on the UI thread, shortly after the mode, the tool or its shape changed. Several changes in a row can be one notice. A tool of an extension that gets another shape raises nothing.</summary>
    event Func<LevelMode, Task> Changed;

    /// <summary>Gets the mode and the tool as they are now, also while no level is open.</summary>
    LevelMode Current { get; }
}

/// <summary>
/// The mode of the 3D view with its tool.
/// </summary>
/// <param name="Kind">The mode.</param>
/// <param name="Tool">
/// The name of the tool: one of the editor, such as <c>Selection</c>, <c>Brush</c>, <c>Fill</c>, <c>Smooth</c> or <c>Eraser</c>, or the name of the tool of an extension (<see cref="LevelTool"/>).
/// A later version can add some.
/// </param>
[Experimental(ExperimentalTypes.Tools)]
public sealed record LevelMode(LevelModeKind Kind, string Tool)
{
    /// <summary>Gets the name of the extension that the tool comes from, or <see langword="null"/> for a tool of the editor.</summary>
    public string? Extension { get; init; }

    /// <summary>
    /// Gets the brush of the tool, or <see langword="null"/> for one that works at one place: a <see cref="SectorPatch"/> for the tool that paints a grid of sectors, a <see cref="FloorBrush"/> in the
    /// mode that places objects, or what the extension gave to its tool.
    /// </summary>
    public ToolShape? Shape { get; init; }
}

/// <summary>
/// The modes of the editor. A later version can add some.
/// </summary>
[Experimental(ExperimentalTypes.Tools)]
public enum LevelModeKind
{
    /// <summary>The user shapes the rooms.</summary>
    Geometry,

    /// <summary>The 2D map covers the 3D view.</summary>
    Map,

    /// <summary>The user textures the faces.</summary>
    FaceTexturing,

    /// <summary>The rooms are shown with their light.</summary>
    Lighting,

    /// <summary>The user paints with objects.</summary>
    ObjectPlacement
}
