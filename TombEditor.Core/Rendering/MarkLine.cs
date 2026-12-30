using System.Numerics;

namespace TombEditor.Rendering;

/// <summary>
/// A line of an extension in the 3D view.
/// </summary>
/// <param name="From">One end, in units from the place of its room.</param>
/// <param name="To">The other end.</param>
/// <param name="Color">The color.</param>
public readonly record struct MarkLine(Vector3 From, Vector3 To, Vector4 Color);
