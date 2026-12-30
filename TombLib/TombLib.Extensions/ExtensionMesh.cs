using System.Collections.Generic;
using System.Numerics;

namespace TombLib.Extensions;

/// <summary>
/// A mesh as data, such as one of a wad. X is east, Y is up and Z is north, in the units of a level, where a sector is 1024 long.
/// </summary>
/// <param name="Corners">The corners that the faces share.</param>
/// <param name="Faces">The triangles and quads.</param>
public sealed record ExtensionMesh(IReadOnlyList<MeshCorner> Corners, IReadOnlyList<MeshFace> Faces)
{
    /// <summary>Gets the name, or <see langword="null"/> for none.</summary>
    public string? Name { get; init; }

    /// <summary>Gets whether the engine leaves the mesh out where the object has a skin (<see cref="WadModel.Skin"/>).</summary>
    public bool IsHidden { get; init; }

    /// <summary>Gets whether the colors of the corners light the mesh. Without it, the lights of the level do, by the directions of the corners.</summary>
    public bool IsLitByColors { get; init; }

    /// <summary>Gets the sphere in which the older games look for hits before they look at the faces, or <see langword="null"/> for one that fits the corners.</summary>
    public MeshSphere? Sphere { get; init; }
}

/// <summary>
/// The sphere around a mesh.
/// </summary>
/// <param name="Center">The center.</param>
/// <param name="Radius">The radius.</param>
public readonly record struct MeshSphere(Vector3 Center, float Radius);

/// <summary>
/// A corner of a mesh.
/// </summary>
/// <param name="Position">The place.</param>
public readonly record struct MeshCorner(Vector3 Position)
{
    /// <summary>Gets the direction away from the surface, or <see langword="null"/> when the mesh has none.</summary>
    public Vector3? Normal { get; init; }

    /// <summary>Gets red, green and blue of the light that the mesh brings along, where 1 is the usual brightness, or <see langword="null"/> when the mesh has none.</summary>
    public Vector3? Color { get; init; }

    /// <summary>
    /// Gets the bones that move the corner when the mesh is the skin of an object (<see cref="WadModel.Skin"/>), or <see langword="null"/> when the mesh has none. The list is empty for a corner that
    /// nothing moves.
    /// </summary>
    /// <remarks>A wad keeps the four strongest bones of a corner, with strengths that add up to 1.</remarks>
    public IReadOnlyList<BoneWeight>? Weights { get; init; }

    /// <summary>Gets how much the corner glows by itself in TombEngine, from 0 to 63.</summary>
    public int Glow { get; init; }

    /// <summary>Gets how much the corner goes up and down in TombEngine, from 0 to 63.</summary>
    public int Move { get; init; }
}

/// <summary>
/// How much a bone moves a corner of a skin.
/// </summary>
/// <param name="Bone">The bone, by its place in <see cref="WadModel.Parts"/>.</param>
/// <param name="Strength">The strength, from 0 to 1.</param>
public readonly record struct BoneWeight(int Bone, float Strength);

/// <summary>
/// A triangle or a quad of a mesh. Seen from its front, the corners go around clockwise.
/// </summary>
/// <param name="Corner1">The first corner, by its place in <see cref="ExtensionMesh.Corners"/>.</param>
/// <param name="Corner2">The second corner.</param>
/// <param name="Corner3">The third corner.</param>
/// <param name="Corner4">The fourth corner, or <see langword="null"/> for a triangle.</param>
public sealed record MeshFace(int Corner1, int Corner2, int Corner3, int? Corner4 = null)
{
    /// <summary>Gets the texture, or <see langword="null"/> for none.</summary>
    public MeshTexture? Texture { get; init; }

    /// <summary>Gets how much the face shines, from 0 to 63.</summary>
    public int Shine { get; init; }
}

/// <summary>
/// The part of a picture that a face of a mesh shows.
/// </summary>
/// <param name="Picture">The picture. Faces of one mesh that show the same picture have the same instance.</param>
/// <param name="Corner1">The place of the first corner of the face in the picture, in pixels from the top left.</param>
/// <param name="Corner2">The place of the second corner.</param>
/// <param name="Corner3">The place of the third corner.</param>
/// <param name="Corner4">The place of the fourth corner. It means nothing in a triangle.</param>
public sealed record MeshTexture(ExtensionPicture Picture, Vector2 Corner1, Vector2 Corner2, Vector2 Corner3, Vector2 Corner4)
{
    /// <summary>Gets the name of the blend mode, such as <c>Normal</c> or <c>Additive</c>.</summary>
    public string Blend { get; init; } = "Normal";

    /// <summary>Gets whether the face shows from both sides.</summary>
    public bool IsDoubleSided { get; init; }

    /// <summary>
    /// Gets the part of the picture that goes into the level together with what the face shows, such as a whole page that many faces share. An empty part is for a face that brings only what it shows, and
    /// <see langword="null"/> leaves it to the program, which takes the whole picture unless that is too large for the engine.
    /// </summary>
    public PictureArea? Area { get; init; }
}

/// <summary>
/// A part of a picture.
/// </summary>
/// <param name="Start">The top left corner, in pixels.</param>
/// <param name="End">The bottom right corner, in pixels.</param>
public readonly record struct PictureArea(Vector2 Start, Vector2 End);
