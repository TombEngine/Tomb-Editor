#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// A face of a room as the editor draws it, with its texture: the corners in world units and the texture coordinates in pixels, both in the order of the texture coordinates of the
/// face (<see cref="TextureArea.TexCoord0"/> first), so corner <c>i</c> shows texture coordinate <c>i</c>.
/// </summary>
public sealed class TexturedFace
{
    private static readonly int[][] s_quadTriangles = [[2, 3, 1], [0, 1, 3]];
    private static readonly int[][] s_triangle = [[0, 1, 2]];

    /// <summary>
    /// Initializes a new instance of the <see cref="TexturedFace"/> class.
    /// </summary>
    /// <param name="room">The room of the face.</param>
    /// <param name="identity">The sector of the room and the face of the sector.</param>
    /// <param name="texture">The texture that the face shows.</param>
    /// <param name="corners">The corners: three for a triangle, four for a quad, in world units.</param>
    /// <param name="uvs">The texture coordinates of the corners, in pixels of the texture.</param>
    public TexturedFace(Room room, SectorFaceIdentity identity, Texture texture, IReadOnlyList<Vector3> corners, IReadOnlyList<Vector2> uvs)
    {
        Room = room;
        Identity = identity;
        Texture = texture;
        Corners = corners;
        Uvs = uvs;
    }

    /// <summary>Gets the room of the face.</summary>
    public Room Room { get; }

    /// <summary>Gets the sector of the room and the face of the sector.</summary>
    public SectorFaceIdentity Identity { get; }

    /// <summary>Gets the texture that the face shows.</summary>
    public Texture Texture { get; }

    /// <summary>Gets the corners, in world units.</summary>
    public IReadOnlyList<Vector3> Corners { get; }

    /// <summary>Gets the texture coordinates of the corners, in pixels.</summary>
    public IReadOnlyList<Vector2> Uvs { get; }

    /// <summary>Gets whether the face has four corners.</summary>
    public bool IsQuad
        => Corners.Count == 4;

    /// <summary>
    /// Gets the triangles that the face is drawn with, as indexes of its corners: one for a triangle, two for a quad (split between corners 1 and 3, as the room geometry splits it).
    /// </summary>
    public IReadOnlyList<int[]> Triangles
        => IsQuad ? s_quadTriangles : s_triangle;

    /// <summary>
    /// Gets the box around the texture coordinates.
    /// </summary>
    /// <returns>The box, in pixels of the texture.</returns>
    public Rectangle2 GetTextureBounds()
    {
        Vector2 min = Uvs[0];
        Vector2 max = Uvs[0];

        for (int i = 1; i < Uvs.Count; i++)
        {
            min = Vector2.Min(min, Uvs[i]);
            max = Vector2.Max(max, Uvs[i]);
        }

        return new Rectangle2(min, max);
    }

    /// <inheritdoc />
    public override string ToString()
        => $"{Room.Name} ({Identity.Position.X}, {Identity.Position.Y}) {Identity.Face}";
}
