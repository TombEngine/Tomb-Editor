#nullable enable

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>
/// The heights of a floor or ceiling shape: the first triangle at its three corners and the second triangle at its own corner, and how much higher the
/// second triangle is than the first at the two corners on the diagonal. The rules of an engine write a diagonal step into these.
/// </summary>
/// <param name="XnZn">The height of the corner of the lower X and the lower Z.</param>
/// <param name="XnZp">The height of the corner of the lower X and the higher Z.</param>
/// <param name="XpZn">The height of the corner of the higher X and the lower Z.</param>
/// <param name="XpZp">The height of the corner of the higher X and the higher Z.</param>
/// <param name="StepAtXn">How much higher the second triangle is at the corner of the diagonal on negative X.</param>
/// <param name="StepAtXp">How much higher the second triangle is at the corner of the diagonal on positive X.</param>
/// <param name="StepHalfIsApproximated">Whether the step half of a diagonal step does not get its drawn shape (see
/// <see cref="RoomSectorShape.StepHalfIsApproximated"/>).</param>
internal readonly record struct ShapeHeights(int XnZn, int XnZp, int XpZn, int XpZp, int StepAtXn, int StepAtXp, bool StepHalfIsApproximated);
