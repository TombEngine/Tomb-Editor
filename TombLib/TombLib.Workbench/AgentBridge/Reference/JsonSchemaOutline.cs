using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace TombLib.Workbench.AgentBridge.Reference;

/// <summary>
/// Flattens the JSON Schema of the arguments or the answer of a command into rows that a person reads: every property at any depth, with its path, its type in words,
/// whether it is required, its default and its description.
/// </summary>
/// <remarks>
/// <para>
/// The schemas are the ones that the command library makes from the argument and answer types: objects with <c>properties</c> and <c>required</c>, arrays with
/// <c>items</c>, a type or a list of types (<c>["integer","null"]</c> for a value that may be null), <c>enum</c>, <c>default</c>, the bounds <c>minimum</c>, <c>maximum</c>,
/// <c>minItems</c>, <c>maxItems</c> and <c>maxLength</c>, and <c>$ref</c> to a shape that appeared before in the same schema (a JSON Pointer such as
/// <c>#/properties/wads/items</c>). A <c>$ref</c> is named by the path of the shape it points to and is not expanded again, so a shape that repeats is described once.
/// </para>
/// <para>
/// The rows come in the order of the schema, each object before the fields inside it, so the order of the rows is stable as long as the types are.
/// </para>
/// </remarks>
public static class JsonSchemaOutline
{
    private const string PropertiesKeyword = "properties";
    private const string ItemsKeyword = "items";
    private const string RefKeyword = "$ref";

    /// <summary>
    /// Flattens the properties of an object schema.
    /// </summary>
    /// <param name="schema">The schema of an object, such as the arguments or the answer of a command.</param>
    /// <returns>A row for every property at any depth; none when the schema has no properties.</returns>
    public static IReadOnlyList<SchemaField> Flatten(JsonElement schema)
    {
        List<SchemaField> fields = [];

        AddProperties(schema, prefix: string.Empty, fields);

        return fields;
    }

    /// <summary>
    /// Names the shape that a JSON Pointer of a <c>$ref</c> points to, as a path of the rows of <see cref="Flatten"/>.
    /// </summary>
    /// <param name="pointer">The pointer, such as <c>#/properties/wads/items</c>.</param>
    /// <returns>The path, such as <c>wads[]</c>, or <c>the top level</c> for the whole schema.</returns>
    public static string DescribePointer(string pointer)
    {
        string[] tokens = [.. pointer.TrimStart('#').Split('/').Where(static token => token.Length > 0).Select(UnescapeToken)];
        var path = new List<string>();

        for (int i = 0; i < tokens.Length; i++)
        {
            if (tokens[i] == ItemsKeyword && path.Count > 0)
                path[^1] += "[]";
            else if (tokens[i] == PropertiesKeyword && i + 1 < tokens.Length)
                path.Add(tokens[++i]);
            else
                path.Add(tokens[i]);
        }

        return path.Count == 0 ? "the top level" : string.Join('.', path);
    }

    private static void AddProperties(JsonElement schema, string prefix, List<SchemaField> fields)
    {
        if (schema.ValueKind != JsonValueKind.Object || !schema.TryGetProperty(PropertiesKeyword, out JsonElement properties) || properties.ValueKind != JsonValueKind.Object)
            return;

        HashSet<string> required = ReadRequired(schema);

        foreach (JsonProperty property in properties.EnumerateObject())
        {
            string path = prefix + property.Name;
            JsonElement field = property.Value;

            fields.Add(new SchemaField(path, DescribeType(field), required.Contains(property.Name), ReadDefault(field), ReadString(field, "description")));
            AddNested(field, path, fields);
        }
    }

    // The fields inside an object, or inside the items of an array (path[]), at any depth; a $ref is described where it points to.
    private static void AddNested(JsonElement field, string path, List<SchemaField> fields)
    {
        if (field.ValueKind != JsonValueKind.Object || field.TryGetProperty(RefKeyword, out _))
            return;

        if (field.TryGetProperty(PropertiesKeyword, out _))
            AddProperties(field, path + ".", fields);
        else if (field.TryGetProperty(ItemsKeyword, out JsonElement items))
            AddNested(items, path + "[]", fields);
    }

    private static string DescribeType(JsonElement field)
    {
        if (field.ValueKind != JsonValueKind.Object)
            return "any";

        if (ReadString(field, RefKeyword) is { } pointer)
            return "same shape as " + DescribePointer(pointer);

        string type;

        if (field.TryGetProperty("enum", out JsonElement values) && values.ValueKind == JsonValueKind.Array)
            type = "one of: " + string.Join(", ", values.EnumerateArray().Select(DescribeValue));
        else if (field.TryGetProperty("type", out JsonElement types))
            type = DescribeTypes(field, types);
        else
            type = field.TryGetProperty(PropertiesKeyword, out _) ? "object" : "any";

        return type + DescribeBounds(field);
    }

    // A type, or a list of types where null means that the value may be null: ["integer","null"] is "integer or null".
    private static string DescribeTypes(JsonElement field, JsonElement types)
    {
        if (types.ValueKind == JsonValueKind.String)
            return NameType(field, types.GetString() ?? "any");

        if (types.ValueKind != JsonValueKind.Array)
            return "any";

        string[] names = [.. types.EnumerateArray().Select(static type => type.GetString() ?? "any")];
        string[] values = [.. names.Where(static name => name != "null").Select(name => NameType(field, name))];

        if (values.Length == 0)
            return "null";

        string joined = string.Join(" or ", values);

        return names.Contains("null") ? joined + " or null" : joined;
    }

    private static string NameType(JsonElement field, string type)
    {
        if (type != "array")
            return type;

        if (!field.TryGetProperty(ItemsKeyword, out JsonElement items))
            return "array";

        // An item type of several words is set apart, so "array of (integer or null) or null" says which value may be null.
        string itemType = DescribeItems(items);

        return itemType.Contains(' ') ? "array of (" + itemType + ")" : "array of " + itemType;
    }

    // The items of an array, named without their own bounds, which belong to them and not to the array.
    private static string DescribeItems(JsonElement items)
    {
        if (items.ValueKind == JsonValueKind.Object && ReadString(items, RefKeyword) is { } pointer)
            return "same shape as " + DescribePointer(pointer);

        if (items.ValueKind == JsonValueKind.Object && items.TryGetProperty("type", out JsonElement types))
            return DescribeTypes(items, types);

        return DescribeType(items);
    }

    private static string DescribeBounds(JsonElement field)
    {
        string? minimum = ReadNumber(field, "minimum");
        string? maximum = ReadNumber(field, "maximum");
        string? minItems = ReadNumber(field, "minItems");
        string? maxItems = ReadNumber(field, "maxItems");
        string? maxLength = ReadNumber(field, "maxLength");
        var bounds = new List<string>();

        if (minimum is not null && maximum is not null)
            bounds.Add(minimum + " to " + maximum);
        else if (minimum is not null)
            bounds.Add("at least " + minimum);
        else if (maximum is not null)
            bounds.Add("at most " + maximum);

        if (minItems is not null && maxItems is not null)
            bounds.Add(minItems + " to " + maxItems + " items");
        else if (minItems is not null)
            bounds.Add("at least " + minItems + " items");
        else if (maxItems is not null)
            bounds.Add("at most " + maxItems + " items");

        if (maxLength is not null)
            bounds.Add("at most " + maxLength + " characters");

        return bounds.Count == 0 ? string.Empty : ", " + string.Join(", ", bounds);
    }

    private static string DescribeValue(JsonElement value)
        => value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.Null => "null",
            _ => value.GetRawText()
        };

    private static HashSet<string> ReadRequired(JsonElement schema)
    {
        if (!schema.TryGetProperty("required", out JsonElement required) || required.ValueKind != JsonValueKind.Array)
            return [];

        return [.. required.EnumerateArray().Where(static name => name.ValueKind == JsonValueKind.String).Select(static name => name.GetString() ?? string.Empty)];
    }

    private static string? ReadDefault(JsonElement field)
    {
        if (field.ValueKind != JsonValueKind.Object || !field.TryGetProperty("default", out JsonElement value) || value.ValueKind == JsonValueKind.Null)
            return null;

        return value.GetRawText();
    }

    private static string? ReadString(JsonElement field, string name)
    {
        if (field.ValueKind != JsonValueKind.Object || !field.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
            return null;

        return value.GetString();
    }

    private static string? ReadNumber(JsonElement field, string name)
    {
        if (!field.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Number)
            return null;

        return value.TryGetInt64(out long whole) ? whole.ToString(CultureInfo.InvariantCulture) : value.GetDouble().ToString("R", CultureInfo.InvariantCulture);
    }

    // A JSON Pointer writes "~" as "~0" and "/" as "~1" inside a token.
    private static string UnescapeToken(string token)
        => token.Replace("~1", "/").Replace("~0", "~");
}
