using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// A place on a floor, a ceiling or a wall, from 0 to 1024 each way, as the corners of added faces have it (<see cref="AddedCorner"/>).
/// </summary>
/// <param name="Along">The place along the face: along X on a floor or a ceiling, and from left to right on a wall as the room sees it.</param>
/// <param name="Up">The place across it: along Z on a floor or a ceiling, and from the lower to the upper edge on a wall.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public readonly record struct FacePlace(float Along, float Up);
