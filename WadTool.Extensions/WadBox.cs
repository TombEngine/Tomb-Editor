using System.Numerics;

namespace WadTool.Extensions;

/// <summary>
/// A box along the axes of an object, such as the one that the game takes for the size of a static.
/// </summary>
/// <param name="Lowest">The corner with the lowest values. The Y axis points up.</param>
/// <param name="Highest">The corner with the highest values.</param>
public readonly record struct WadBox(Vector3 Lowest, Vector3 Highest);
