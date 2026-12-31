namespace TombLib.Workbench.AgentBridge.Reference;

/// <summary>
/// One field of a JSON Schema, as a row of a reference: a property of the arguments or of the answer of a command, at any depth.
/// </summary>
/// <param name="Path">
/// Where the field sits, from the top of the schema: the names of the properties joined by dots, and <c>[]</c> after an array for a field of its items, such as
/// <c>rooms[].portals[].room</c>.
/// </param>
/// <param name="Type">The type in words, such as <c>integer</c>, <c>integer or null</c>, <c>array of object</c> or <c>one of: a, b</c>.</param>
/// <param name="IsRequired">Whether the object that holds the field requires it.</param>
/// <param name="Default">The default value as JSON text, or <see langword="null"/> when the schema names none or names <c>null</c>.</param>
/// <param name="Description">What the field means, or <see langword="null"/> when the schema says nothing.</param>
public sealed record SchemaField(string Path, string Type, bool IsRequired, string? Default, string? Description);
