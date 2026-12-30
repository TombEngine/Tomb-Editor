using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// A line through the level that begins at a place.
/// </summary>
/// <param name="Position">Where it begins, in units.</param>
/// <param name="Direction">Where it goes. The editor gives it with the length 1 and takes it in any length but 0.</param>
[Experimental(ExperimentalTypes.Tools)]
public readonly record struct ViewRay(Vector3 Position, Vector3 Direction);
