#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// How the texture managers of the compilers find an existing texture info for the corners of a face: the corners may start at any corner of the
/// texture info (the face is then turned, see <see cref="FaceCorners"/>), and each engine has its own idea of how close two corners must be. The
/// lookup of the animations allows a few pixels; every other lookup asks for the same corners.
/// </summary>
internal abstract class TexInfoLookupRules
{
    /// <summary>The result of <see cref="FindRotation"/> when the corners do not match.</summary>
    public const int NoMatch = -1;

    private protected TexInfoLookupRules() { }

    /// <summary>Gets the rules of the classic compiler: each corner within the margin on each axis.</summary>
    public static TexInfoLookupRules Classic { get; } = new ClassicTexInfoLookupRules();

    /// <summary>Gets the rules of the TombEngine compiler: the corners of a quad within the margin together, those of a triangle each.</summary>
    public static TexInfoLookupRules TombEngine { get; } = new TombEngineTexInfoLookupRules();

    /// <summary>
    /// Gets a value that says whether a parent area takes in the children of another one from the last to the first. The order decides which texture info a
    /// face gets when two of them show the same corners.
    /// </summary>
    public virtual bool TakesInBackwards
        => false;

    /// <summary>Finds by how many corners the corners of a face are turned against those of a texture info.</summary>
    /// <param name="existing">The corners of the texture info: three for a triangle, four for a quad.</param>
    /// <param name="incoming">The corners of the face.</param>
    /// <param name="margin">How far apart two corners may be, in pixels; zero asks for the same corners.</param>
    /// <returns>
    /// The number of corners to turn the face by, <c>0</c> when the corners match as they are, or <see cref="NoMatch"/> when they do not match at any
    /// turn or are not both triangles or both quads.
    /// </returns>
    public int FindRotation(ReadOnlySpan<Vector2> existing, ReadOnlySpan<Vector2> incoming, float margin)
    {
        int count = existing.Length;

        if (count != incoming.Length || count < 3 || count > 4)
            return NoMatch;

        for (int shift = 0; shift < count; shift++)
        {
            if (CornersMatch(existing, incoming, shift, margin))
                return shift == 0 ? 0 : count - shift;
        }

        return NoMatch;
    }

    /// <summary>Gets a value that says whether two textures show the same picture, so that their areas can share a parent area.</summary>
    /// <param name="first">The first texture.</param>
    /// <param name="second">The second texture.</param>
    public abstract bool IsSameTexture(Texture first, Texture second);

    /// <summary>Gets a value that says whether each corner of a texture info matches the corner of a face that is a shift further on.</summary>
    /// <param name="existing">The corners of the texture info.</param>
    /// <param name="incoming">The corners of the face, as many as <paramref name="existing"/>.</param>
    /// <param name="shift">How many corners further on the face the matching corner is.</param>
    /// <param name="margin">How far apart two corners may be, in pixels.</param>
    private protected abstract bool CornersMatch(ReadOnlySpan<Vector2> existing, ReadOnlySpan<Vector2> incoming, int shift, float margin);
}
