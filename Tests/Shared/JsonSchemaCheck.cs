using System.IO;
using System.Text.Json;

namespace TestSupport;

/// <summary>
/// Checks a JSON value against the schemas that the command framework writes for the arguments and answers of a command: <c>type</c> (one name or a list),
/// <c>enum</c>, <c>properties</c> with <c>additionalProperties</c> and <c>required</c>, <c>items</c>, and <c>$ref</c> to a place in the same schema.
/// Other keywords are not checked.
/// </summary>
internal static class JsonSchemaCheck
{
    /// <summary>
    /// Finds where a value breaks a schema.
    /// </summary>
    /// <param name="schema">The schema.</param>
    /// <param name="value">The value.</param>
    /// <param name="partial">Whether the value is a part of a whole value, as an answer that a document shows: the required properties may be missing.</param>
    /// <returns>Where and how the value breaks the schema; empty when it does not.</returns>
    public static IReadOnlyList<string> FindProblems(JsonElement schema, JsonElement value, bool partial)
    {
        var problems = new List<string>();

        Check(schema, schema, value, "$", partial, problems);

        return problems;
    }

    /// <summary>
    /// Finds the members that a schema of arguments requires although they may be null. The command framework requires every member without a default, so a member that may be null and
    /// has no default must be sent, if only as null: a caller who leaves it out, as its description allows, is refused.
    /// </summary>
    /// <param name="schema">The schema of the arguments of a command.</param>
    /// <returns>The paths of those members; empty when there are none.</returns>
    public static IReadOnlyList<string> FindRequiredNullableMembers(JsonElement schema)
    {
        var members = new List<string>();

        FindRequiredNullableMembers(schema, schema, "$", members, []);

        return members;
    }

    private static void FindRequiredNullableMembers(JsonElement root, JsonElement schema, string path, List<string> members, HashSet<string> visited)
    {
        if (schema.TryGetProperty("$ref", out JsonElement reference) && !visited.Add(reference.GetString() ?? string.Empty))
            return;

        schema = Resolve(root, schema);

        if (schema.TryGetProperty("items", out JsonElement items))
            FindRequiredNullableMembers(root, items, path + "[]", members, visited);

        if (!schema.TryGetProperty("properties", out JsonElement properties))
            return;

        HashSet<string> required = schema.TryGetProperty("required", out JsonElement names) ? [.. names.EnumerateArray().Select(name => name.GetString() ?? string.Empty)] : [];

        foreach (JsonProperty property in properties.EnumerateObject())
        {
            JsonElement propertySchema = Resolve(root, property.Value);

            if (required.Contains(property.Name) && propertySchema.TryGetProperty("type", out JsonElement type) && TypeNames(type).Contains("null"))
                members.Add(path + "." + property.Name);

            FindRequiredNullableMembers(root, property.Value, path + "." + property.Name, members, visited);
        }
    }

    private static void Check(JsonElement root, JsonElement schema, JsonElement value, string path, bool partial, List<string> problems)
    {
        schema = Resolve(root, schema);

        if (schema.TryGetProperty("enum", out JsonElement choices) && !choices.EnumerateArray().Any(choice => SameValue(choice, value)))
        {
            problems.Add($"{path}: {value.GetRawText()} is none of {choices.GetRawText()}.");
            return;
        }

        if (schema.TryGetProperty("type", out JsonElement type) && !TypeNames(type).Any(name => HasType(value, name)))
        {
            problems.Add($"{path}: {value.GetRawText()} is not of the type {type.GetRawText()}.");
            return;
        }

        if (value.ValueKind == JsonValueKind.Object && schema.TryGetProperty("properties", out JsonElement properties))
            CheckObject(root, schema, properties, value, path, partial, problems);

        if (value.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out JsonElement items))
        {
            int index = 0;

            foreach (JsonElement item in value.EnumerateArray())
                Check(root, items, item, $"{path}[{index++}]", partial, problems);
        }
    }

    private static void CheckObject(JsonElement root, JsonElement schema, JsonElement properties, JsonElement value, string path, bool partial, List<string> problems)
    {
        bool closed = schema.TryGetProperty("additionalProperties", out JsonElement additional) && additional.ValueKind == JsonValueKind.False;

        foreach (JsonProperty property in value.EnumerateObject())
        {
            if (properties.TryGetProperty(property.Name, out JsonElement propertySchema))
                Check(root, propertySchema, property.Value, path + "." + property.Name, partial, problems);
            else if (closed)
                problems.Add($"{path}: the schema has no property {property.Name}.");
        }

        if (partial || !schema.TryGetProperty("required", out JsonElement required))
            return;

        foreach (JsonElement name in required.EnumerateArray())
        {
            if (!value.TryGetProperty(name.GetString() ?? string.Empty, out _))
                problems.Add($"{path}: the required property {name.GetString()} is missing.");
        }
    }

    // A reference such as #/properties/object/properties/area names a place in the root of the schema.
    private static JsonElement Resolve(JsonElement root, JsonElement schema)
    {
        if (!schema.TryGetProperty("$ref", out JsonElement reference) || reference.GetString() is not { } pointer || !pointer.StartsWith("#/", StringComparison.Ordinal))
            return schema;

        JsonElement target = root;

        foreach (string segment in pointer[2..].Split('/'))
        {
            if (!target.TryGetProperty(segment, out target))
                throw new InvalidDataException($"The schema reference {pointer} leads nowhere.");
        }

        return target;
    }

    private static IEnumerable<string> TypeNames(JsonElement type)
        => type.ValueKind == JsonValueKind.Array ? type.EnumerateArray().Select(name => name.GetString() ?? string.Empty) : [type.GetString() ?? string.Empty];

    private static bool HasType(JsonElement value, string name)
    {
        return name switch
        {
            "object" => value.ValueKind == JsonValueKind.Object,
            "array" => value.ValueKind == JsonValueKind.Array,
            "string" => value.ValueKind == JsonValueKind.String,
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "null" => value.ValueKind == JsonValueKind.Null,
            "number" => value.ValueKind == JsonValueKind.Number,
            "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
            _ => false
        };
    }

    private static bool SameValue(JsonElement choice, JsonElement value)
    {
        return choice.ValueKind == value.ValueKind
            && (choice.ValueKind == JsonValueKind.String ? choice.GetString() == value.GetString() : choice.GetRawText() == value.GetRawText());
    }
}
