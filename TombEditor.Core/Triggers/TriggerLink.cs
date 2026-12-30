using System.Numerics;

namespace TombEditor.Triggers;

/// <summary>The way from a trigger to an object that it acts on, as the 3D view draws it.</summary>
/// <param name="From">The middle of the trigger, in the world.</param>
/// <param name="To">The middle of the object, in the world.</param>
public readonly record struct TriggerLink(Vector3 From, Vector3 To);
