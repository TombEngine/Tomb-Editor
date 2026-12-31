#nullable enable

using System.Numerics;

namespace TombLib.Graphics;

/// <summary>
/// Tells how long a pixel of a view is at a place in the world, for things that keep their size on the screen.
/// </summary>
public readonly struct PixelSize
{
    private readonly Vector4 _depth;
    private readonly float _factor;

    /// <summary>Initializes a new instance of the <see cref="PixelSize"/> struct.</summary>
    /// <param name="viewProjection">The matrix of the view. It can have a perspective or none.</param>
    /// <param name="viewportHeight">The height of the view in pixels.</param>
    public PixelSize(in Matrix4x4 viewProjection, float viewportHeight)
    {
        var up = new Vector3(viewProjection.M12, viewProjection.M22, viewProjection.M32);

        _depth = new Vector4(viewProjection.M14, viewProjection.M24, viewProjection.M34, viewProjection.M44);
        _factor = viewportHeight > 0.0f ? 2.0f / (viewportHeight * up.Length()) : 0.0f;
    }

    /// <summary>Gets the length of a pixel.</summary>
    /// <param name="position">The place in the world.</param>
    /// <returns>The length in units of the world, or 0 behind the viewer.</returns>
    public float At(Vector3 position)
    {
        float depth = DepthAt(position);

        return depth > 0.0f ? depth * _factor : 0.0f;
    }

    /// <summary>Gets how far a place is in front of the viewer.</summary>
    /// <param name="position">The place in the world.</param>
    /// <returns>The distance along the way that the viewer looks, negative behind the viewer. It is always 1 in a view without a perspective.</returns>
    public float DepthAt(Vector3 position)
        => Vector4.Dot(_depth, new Vector4(position, 1.0f));
}
