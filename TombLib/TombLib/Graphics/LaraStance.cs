#nullable enable

using System.Linq;
using TombLib.Wad;

namespace TombLib.Graphics;

/// <summary>Finds the animation in which Lara stands still. Her first animation in the wads of the games is a run.</summary>
public static class LaraStance
{
    // The state of an animation in which she stands still, the same in every engine.
    private const uint StandingState = 2;

    /// <summary>Finds the animation.</summary>
    /// <param name="lara">Lara.</param>
    /// <returns>The first animation of the state with a key frame, else her first one with a key frame, or <see langword="null"/>.</returns>
    public static WadAnimation? AnimationOf(WadMoveable lara)
    {
        return lara.Animations.FirstOrDefault(static candidate => candidate.StateId == StandingState && candidate.KeyFrames.Count > 0)
            ?? lara.Animations.FirstOrDefault(static candidate => candidate.KeyFrames.Count > 0);
    }

    /// <summary>Gets Lara as she stands still.</summary>
    /// <param name="lara">Lara.</param>
    /// <returns>A moveable of its own with her bones and that one animation.</returns>
    public static WadMoveable Of(WadMoveable lara)
    {
        var standing = new WadMoveable(lara.Id) { Skin = lara.Skin };

        standing.Bones.AddRange(lara.Bones);

        if (AnimationOf(lara) is { } animation)
            standing.Animations.Add(animation);

        return standing;
    }
}
