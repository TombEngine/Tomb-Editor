#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.Rules;

/// <summary>The arguments of <c>rules.set-only-squares</c>.</summary>
/// <param name="OnlySquares">Whether agents may make only square floors and ceilings.</param>
public sealed record SetOnlySquaresArguments(
    [property: Description("Whether the box \"Only square floors and ceilings (no triangles)\" of the level settings is ticked.")] bool OnlySquares);

/// <summary>What <c>rules.set-only-squares</c> answers.</summary>
/// <param name="Changed">Whether the box changed.</param>
/// <param name="Triangles">The rules for triangles after the change.</param>
/// <param name="Fingerprint">The fingerprint of <c>rules.get</c> after the change.</param>
public sealed record OnlySquaresResult(
    [property: Description("Whether the box changed; false when the level had this value already (then there is no undo step).")] bool Changed,
    [property: Description("Whether you may make triangles after the change, as rules.get answers it.")] TriangleRules Triangles,
    [property: Description("The fingerprint that rules.get answers after the change, so the rules need not be read again to compare them later.")] string Fingerprint);
