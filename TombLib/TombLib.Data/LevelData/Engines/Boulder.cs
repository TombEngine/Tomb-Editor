#nullable enable

using System.Numerics;
using TombLib.Wad;

namespace TombLib.LevelData.Engines;

/// <summary>
/// What a boulder looks at in the direction that it is turned to. In every frame, also in the first one, the game stops it when the floor ahead is higher than the boulder or a wall
/// (<see cref="Analysis.BoulderStart"/>), and in most engines also below a low ceiling.
/// </summary>
/// <param name="Ahead">How far from its middle it looks, in world units, or <see langword="null"/> for the depth of its model.</param>
/// <param name="Headroom">Which space it needs ahead.</param>
/// <param name="Height">How high that space has to be, in world units, or <see langword="null"/> for the height of its model.</param>
public sealed record Boulder(float? Ahead, BoulderHeadroom Headroom = BoulderHeadroom.None, float? Height = null)
{
    // TRX rounds the height of a model up to half a click, and above three clicks down to a multiple of three clicks.
    private const int HalfClick = 128;
    private const int LargeStep = 768;

    /// <summary>Gives the numbers of a boulder with a certain model.</summary>
    /// <param name="model">The model, whose first key frame has the collision box that the game measures.</param>
    /// <returns>The boulder, with <see cref="Ahead"/> and <see cref="Height"/> set.</returns>
    public Boulder Fit(WadMoveable model)
    {
        Vector3 size = model.Animations is [{ KeyFrames: [var first, ..] }, ..] ? first.BoundingBox.Size : Vector3.Zero;

        return this with { Ahead = Ahead ?? size.Z, Height = Height ?? (Headroom is BoulderHeadroom.AboveTheFloorAhead ? RoundUp((int)size.Y) : size.Y) };
    }

    private static int RoundUp(int height)
    {
        int rounded = (height + HalfClick - 1) / HalfClick * HalfClick;
        return rounded > LargeStep ? rounded / LargeStep * LargeStep : rounded;
    }
}

/// <summary>From where a boulder measures the height of the space ahead of it.</summary>
public enum BoulderHeadroom
{
    /// <summary>The ceiling has no effect.</summary>
    None,

    /// <summary>From the floor that it lies on. While it falls, the ceiling has no effect.</summary>
    AboveItsFloor,

    /// <summary>From where it is, also while it falls.</summary>
    AboveItself,

    /// <summary>From the floor ahead.</summary>
    AboveTheFloorAhead
}
