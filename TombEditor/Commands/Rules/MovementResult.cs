#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Spatial;

namespace TombEditor.Commands.Rules;

/// <summary>What <c>rules.set-movement</c> and <c>rules.reset-movement</c> answer: the movement limits of the level after the change.</summary>
/// <param name="Changed">The limits that changed.</param>
/// <param name="Movement">The movement limits of the level.</param>
/// <param name="MovementIsDefault">Whether they are the engine defaults.</param>
/// <param name="Fingerprint">The fingerprint of <c>rules.get</c> after the change.</param>
public sealed record MovementResult(
    [property: Description("The names of the limits that changed, as the arguments name them; empty when the level had these values already (then there is no undo step).")] IReadOnlyList<string> Changed,
    [property: Description("The movement limits of the level after the change, which the spatial queries and the route and jump checks now use.")] MovementLimits Movement,
    [property: Description("Whether the movement limits are now the engine defaults.")] bool MovementIsDefault,
    [property: Description("The fingerprint that rules.get answers after the change, so the rules need not be read again to compare them later.")] string Fingerprint);
