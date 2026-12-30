#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>Tells whether an edited copy of an object still has the content of the original, so that an edit without an effect is no change.</summary>
internal static class WadObjectContent
{
    /// <summary>Compares two versions of an object. Their Lua properties are not compared.</summary>
    /// <param name="first">One version.</param>
    /// <param name="second">The other version, of the same kind.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    public static bool IsSame(IWadObject first, IWadObject second) => (first, second) switch
    {
        (WadStatic one, WadStatic other) => IsSame(one, other),
        (WadMoveable one, WadMoveable other) => IsSame(one, other),
        (WadSpriteSequence one, WadSpriteSequence other) => one.Sprites.Select(static sprite => (sprite.Texture, sprite.Alignment)).SequenceEqual(other.Sprites.Select(static sprite => (sprite.Texture, sprite.Alignment))),
        _ => false
    };

    private static bool IsSame(WadStatic first, WadStatic second)
        => first.Flags == second.Flags
            && first.VisibilityBox == second.VisibilityBox
            && first.CollisionBox == second.CollisionBox
            && first.AmbientLight == second.AmbientLight
            && first.Shatter == second.Shatter
            && first.ShatterSoundID == second.ShatterSoundID
            && first.ScaleNote == second.ScaleNote
            && first.Lights.Select(static light => (light.Position, light.Radius, light.Intensity)).SequenceEqual(second.Lights.Select(static light => (light.Position, light.Radius, light.Intensity)))
            && IsSame(first.Mesh, second.Mesh);

    private static bool IsSame(WadMoveable first, WadMoveable second)
        => first.ScaleNote == second.ScaleNote
            && first.Bones.Count == second.Bones.Count
            && first.Bones.Zip(second.Bones).All(static pair => IsSame(pair.First, pair.Second))
            && IsSame(first.Skin, second.Skin)
            && first.Animations.Count == second.Animations.Count
            && first.Animations.Zip(second.Animations).All(static pair => IsSame(pair.First, pair.Second));

    private static bool IsSame(WadBone first, WadBone second)
        => first.Name == second.Name && first.OpCode == second.OpCode && first.Translation == second.Translation && IsSame(first.Mesh, second.Mesh);

    // The content is read only for two objects, which keeps the usual case quick.
    private static bool IsSame(WadMesh? first, WadMesh? second)
        => ReferenceEquals(first, second) || (first is not null && second is not null && first.HasSameContent(second));

    private static bool IsSame(WadAnimation first, WadAnimation second)
        => ReferenceEquals(first, second)
            || (first.Name == second.Name
                && first.FrameRate == second.FrameRate
                && first.StateId == second.StateId
                && first.EndFrame == second.EndFrame
                && first.NextAnimation == second.NextAnimation
                && first.NextFrame == second.NextFrame
                && first.StartVelocity == second.StartVelocity
                && first.EndVelocity == second.EndVelocity
                && first.StartLateralVelocity == second.StartLateralVelocity
                && first.EndLateralVelocity == second.EndLateralVelocity
                && first.BlendFrameCount == second.BlendFrameCount
                && first.BlendCurve == second.BlendCurve
                && first.RootMotion.Flags == second.RootMotion.Flags
                && first.AnimCommands.SequenceEqual(second.AnimCommands)
                && WadStateChangeEdits.Same(first.StateChanges, second.StateChanges)
                && IsSame(first.KeyFrames, second.KeyFrames));

    private static bool IsSame(IReadOnlyList<WadKeyFrame> first, IReadOnlyList<WadKeyFrame> second)
        => first.Count == second.Count && first.Zip(second).All(static pair =>
            ReferenceEquals(pair.First, pair.Second)
                || (pair.First.Offset == pair.Second.Offset
                    && pair.First.BoundingBox == pair.Second.BoundingBox
                    && pair.First.Angles.Select(static angle => angle.Rotations).SequenceEqual(pair.Second.Angles.Select(static angle => angle.Rotations))));
}
