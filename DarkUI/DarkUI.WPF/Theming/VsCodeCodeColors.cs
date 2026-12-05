using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DarkUI.WPF.Theming;

/// <summary>
/// The code colours of a VS Code colour theme file: its <c>tokenColors</c>, <c>semanticTokenColors</c> and <c>semanticHighlighting</c>, with
/// the <c>include</c> chain resolved. <see cref="VsCodeThemeWriter"/> copies them into the theme files it writes, so the editor colours travel
/// with the chrome colours.
/// </summary>
/// <param name="TokenColors">The <c>tokenColors</c> array: the rules of the included file come first, so the including file wins.</param>
/// <param name="SemanticTokenColors">The <c>semanticTokenColors</c> object: a rule of the including file replaces the rule of the same selector.</param>
/// <param name="SemanticHighlighting">The <c>semanticHighlighting</c> flag, or <see langword="null"/> when no file in the chain sets it.</param>
/// <param name="EditorColors">The keys of the <c>colors</c> object whose name starts with <c>editor</c>, with colour text values; a key of the including file replaces the key of the included file.</param>
public sealed record VsCodeCodeColors(JsonArray? TokenColors, JsonObject? SemanticTokenColors, bool? SemanticHighlighting, IReadOnlyDictionary<string, string> EditorColors)
{
    private const int MaxIncludeDepth = 16;

    private static readonly JsonDocumentOptions s_options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>Reads the code colours of a theme file and of the files it includes.</summary>
    /// <param name="path">The path of the theme file.</param>
    public static VsCodeCodeColors Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return Read(path, 0);
    }

    private static VsCodeCodeColors Read(string path, int depth)
    {
        if (depth > MaxIncludeDepth)
            throw new InvalidDataException($"The include chain of '{path}' is deeper than {MaxIncludeDepth} files.");

        var root = JsonNode.Parse(File.ReadAllText(path), null, s_options) as JsonObject
            ?? throw new InvalidDataException($"'{path}' is not a JSON object.");

        var tokenColors = new JsonArray();
        var semanticTokenColors = new JsonObject();
        bool? semanticHighlighting = null;
        var editorColors = new Dictionary<string, string>(StringComparer.Ordinal);

        if (root["include"]?.GetValue<string>() is { } include)
        {
            string includePath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, include));
            var included = Read(includePath, depth + 1);

            foreach (var rule in included.TokenColors?.AsEnumerable() ?? [])
                tokenColors.Add(rule?.DeepClone());

            foreach (var pair in included.SemanticTokenColors?.AsEnumerable() ?? [])
                semanticTokenColors[pair.Key] = pair.Value?.DeepClone();

            semanticHighlighting = included.SemanticHighlighting;

            foreach (var pair in included.EditorColors)
                editorColors[pair.Key] = pair.Value;
        }

        if (root["tokenColors"] is JsonArray ownRules)
        {
            foreach (var rule in ownRules)
                tokenColors.Add(rule?.DeepClone());
        }

        if (root["semanticTokenColors"] is JsonObject ownSemantic)
        {
            foreach (var pair in ownSemantic)
                semanticTokenColors[pair.Key] = pair.Value?.DeepClone();
        }

        if (root["colors"] is JsonObject ownColors)
        {
            foreach (var pair in ownColors)
            {
                if (pair.Key.StartsWith("editor", StringComparison.Ordinal) && pair.Value?.GetValueKind() is JsonValueKind.String)
                    editorColors[pair.Key] = pair.Value.GetValue<string>();
            }
        }

        if (root["semanticHighlighting"] is { } flag && flag.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
            semanticHighlighting = flag.GetValue<bool>();

        return new VsCodeCodeColors(
            tokenColors.Count > 0 ? tokenColors : null,
            semanticTokenColors.Count > 0 ? semanticTokenColors : null,
            semanticHighlighting,
            editorColors);
    }
}
