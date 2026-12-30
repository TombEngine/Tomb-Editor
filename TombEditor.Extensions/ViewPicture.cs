using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// Says how a picture of the level is drawn (<see cref="ILevelView.DrawAsync"/>). What is not said is as the 3D view has it, also what its settings hide.
/// </summary>
/// <param name="Width">The width in pixels, from 16 to 4096.</param>
/// <param name="Height">The height in pixels, from 16 to 4096.</param>
[Experimental(ExperimentalTypes.Tools)]
public sealed record ViewPicture(int Width, int Height)
{
    /// <summary>Gets the camera, or <see langword="null"/> for the one of the view as it is now. Its room does not matter here.</summary>
    public ViewCamera? Camera { get; init; }

    /// <summary>Gets the rooms to draw, or <see langword="null"/> for those that the view shows now.</summary>
    public IReadOnlyCollection<RoomId>? Rooms { get; init; }

    /// <summary>Gets the mode whose look the picture has, or <see langword="null"/> for the present one. The map has none.</summary>
    public LevelModeKind? Mode { get; init; }

    /// <summary>
    /// Gets whether the picture also has what the view shows for the work: the selection, the grid lines, the signs of cameras, lights and other things that the game does not show, and the lines of
    /// extensions (<see cref="ILevelMarks"/>). Names, numbers, the mouse and the handles of the selected object are never in a picture.
    /// </summary>
    public bool WithHelpers { get; init; }
}
