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

    /// <summary>Gets the angle in degrees that the picture covers from its upper to its lower edge, from 1 to 179, or <see langword="null"/> for that of the view.</summary>
    public float? FieldOfView { get; init; }

    /// <summary>Gets the rooms to draw, or <see langword="null"/> for those that the view shows now.</summary>
    public IReadOnlyCollection<RoomId>? Rooms { get; init; }

    /// <summary>
    /// Gets how many portals deep the picture also has the rooms behind the portals of <see cref="Rooms"/>, as the view draws them through portals. Without rooms, it begins at the first selected one, whatever the view shows. With
    /// <see langword="null"/>, no other rooms are drawn.
    /// </summary>
    public int? PortalDepth { get; init; }

    /// <summary>
    /// Gets which contents the picture has, or <see langword="null"/> for those that the view shows, then without the names of the rooms, and with volumes only when it is drawn <see cref="WithHelpers"/>.
    /// </summary>
    /// <example>
    /// The rooms with their names and their static meshes, and nothing else:
    /// <code>
    /// var overview = new ViewPicture(2048, 2048) { Camera = above, Rooms = rooms, Contents = ViewContents.Statics | ViewContents.RoomNames };
    /// </code>
    /// </example>
    public ViewContents? Contents { get; init; }

    /// <summary>
    /// Gets the mode whose look the picture has, or <see langword="null"/> for the present one. The map has none. A room that changed while the view was not in the lighting mode still has the light from before it in a picture
    /// with <see cref="LevelModeKind.Lighting"/>, unless <see cref="ILevelView.LightAsync"/> has lit it.
    /// </summary>
    public LevelModeKind? Mode { get; init; }

    /// <summary>
    /// Gets whether the picture also has what the view shows for the work: the selection, the grid lines, the signs of cameras, lights and other things that the game does not show, and the lines of
    /// extensions (<see cref="ILevelMarks"/>). Names of objects, numbers, the mouse and the handles of the selected object are never in a picture.
    /// </summary>
    public bool WithHelpers { get; init; }
}
