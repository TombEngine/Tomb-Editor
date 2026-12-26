#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>An outer edge of a face: two of its corners, and the triangle of the face that the edge belongs to.</summary>
/// <param name="Face">The index of the face in the list that was searched.</param>
/// <param name="Triangle">The triangle of the face, an entry of <see cref="TexturedFace.Triangles"/>.</param>
/// <param name="From">The corner where the edge starts.</param>
/// <param name="To">The corner where the edge ends.</param>
/// <param name="Opposite">The third corner of the triangle, on the inner side of the edge.</param>
internal sealed record FaceEdge(int Face, int[] Triangle, int From, int To, int Opposite);
