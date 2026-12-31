using TombLib.Rendering;

namespace TombEditor.Viewport;

/// <summary>
/// The coloring of the sectors that the 3D view and the 2D grids draw: the colors of the settings, and the kind of sector (a trigger, a wall, a climbable wall and so on) whose
/// color goes first, which a change brings forward with a short animation. One instance serves the whole program: the coloring holds no level data.
/// </summary>
/// <remarks>
/// Each step of the animation is announced on the messenger of the program (<see cref="SectorColoringChangedMessage"/>); a change of a color of the view in the settings is taken
/// at once and drawn with the next change of the settings. The coloring is used on the UI thread.
/// </remarks>
public interface ISectorColoring
{
    /// <summary>Gets the colors and the order of the kinds of sector that the views draw with; it changes in place, so a view reads it when it draws.</summary>
    SectorColoringInfo Info { get; }

    /// <summary>Brings the color of a kind of sector forward, with an animation when it was not first already.</summary>
    /// <param name="type">The kind of sector.</param>
    void SetPriority(SectorColoringType type);
}
