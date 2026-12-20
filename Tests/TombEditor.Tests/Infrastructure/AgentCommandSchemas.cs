using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The kinds and the schemas of the arguments and answers of the commands that an agent reaches, read from the golden that pins them
/// (<c>Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt</c>, which <c>TombEditorAgentRulesTests</c> compares with the real command host). A test that
/// needs no WPF reads the kinds and the shapes of the commands here instead of from the host.
/// </summary>
internal sealed class AgentCommandSchemas
{
    private const string ArgumentsPrefix = "arguments: ";
    private const string AnswerPrefix = "answer: ";
    private const string IdPrefix = "id: ";
    private const string KindPrefix = "kind: ";

    private readonly Dictionary<string, AgentCommandShape> _shapes;

    private AgentCommandSchemas(Dictionary<string, AgentCommandShape> shapes)
        => _shapes = shapes;

    /// <summary>
    /// Reads the golden.
    /// </summary>
    /// <param name="path">The full path of the golden.</param>
    /// <returns>The schemas, by command id.</returns>
    public static AgentCommandSchemas Read(string path)
    {
        var shapes = new Dictionary<string, AgentCommandShape>(StringComparer.Ordinal);
        string? id = null;
        string? kind = null;
        JsonElement? arguments = null;

        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith(IdPrefix, StringComparison.Ordinal))
            {
                id = line[IdPrefix.Length..];
            }
            else if (line.StartsWith(KindPrefix, StringComparison.Ordinal))
            {
                kind = line[KindPrefix.Length..];
            }
            else if (line.StartsWith(ArgumentsPrefix, StringComparison.Ordinal))
            {
                arguments = Parse(line[ArgumentsPrefix.Length..]);
            }
            else if (line.StartsWith(AnswerPrefix, StringComparison.Ordinal))
            {
                if (id is null || kind is null || arguments is not { } argumentSchema)
                    throw new InvalidDataException($"{path}: an answer comes before the id, the kind and the arguments of its command.");

                string answer = line[AnswerPrefix.Length..];

                shapes[id] = new AgentCommandShape(kind, argumentSchema, answer == "(none)" ? null : Parse(answer));
                id = null;
                kind = null;
                arguments = null;
            }
        }

        return new AgentCommandSchemas(shapes);
    }

    /// <summary>
    /// Gets the kind and the schemas of a command.
    /// </summary>
    /// <param name="id">The id of the command.</param>
    /// <param name="shape">The kind and the schemas.</param>
    /// <returns>Whether the golden has the command.</returns>
    public bool TryGet(string id, [NotNullWhen(true)] out AgentCommandShape? shape)
        => _shapes.TryGetValue(id, out shape);

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);

        return document.RootElement.Clone();
    }
}

/// <summary>
/// The kind and the schemas of one command, as the golden pins them.
/// </summary>
/// <param name="Kind">The kind, as the golden writes it: <c>Action</c> or <c>Query</c>.</param>
/// <param name="Arguments">The schema of the arguments.</param>
/// <param name="Answer">The schema of the answer, or <see langword="null"/> when the command answers nothing.</param>
internal sealed record AgentCommandShape(string Kind, JsonElement Arguments, JsonElement? Answer)
{
    /// <summary>Gets whether the command is a query, which reads state and changes nothing.</summary>
    public bool IsQuery
        => Kind == "Query";
}
