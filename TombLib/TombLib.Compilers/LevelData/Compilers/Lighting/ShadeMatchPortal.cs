#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>A portal of a compiled room as <see cref="PortalShadeMatcher{TColor}"/> reads it.</summary>
/// <param name="AdjoiningRoom">The index of the room beyond the portal among the compiled rooms.</param>
/// <param name="Corners">The four corners of the portal, in the frame of the room's vertices.</param>
/// <param name="Opacity">The opacity of the editor portal the compiled portal stands for, or <see langword="null"/> when it is not known.</param>
internal readonly record struct ShadeMatchPortal(int AdjoiningRoom, IReadOnlyList<VectorInt3> Corners, PortalOpacity? Opacity);
