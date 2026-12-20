using System.IO;
using System.Text.Json;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The schemas of the arguments and answers of the commands that an agent reaches, read from the golden that pins them
/// (<c>Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt</c>, which <c>TombEditorAgentRulesTests</c> compares with the real command host). A test that
/// needs no WPF reads the shapes of the commands here instead of from the host.
/// </summary>
internal sealed class AgentCommandSchemas
{
    private const string ArgumentsPrefix = "arguments: ";
    private const string AnswerPrefix = "answer: ";
    private const string IdPrefix = "id: ";

    private readonly Dictionary<string, (JsonElement Arguments, JsonElement? Answer)> _schemas;

    private AgentCommandSchemas(Dictionary<string, (JsonElement Arguments, JsonElement? Answer)> schemas)
        => _schemas = schemas;

    /// <summary>
    /// Reads the golden.
    /// </summary>
    /// <param name="path">The full path of the golden.</param>
    /// <returns>The schemas, by command id.</returns>
    public static AgentCommandSchemas Read(string path)
    {
        var schemas = new Dictionary<string, (JsonElement Arguments, JsonElement? Answer)>(StringComparer.Ordinal);
        string? id = null;
        JsonElement? arguments = null;

        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith(IdPrefix, StringComparison.Ordinal))
            {
                id = line[IdPrefix.Length..];
            }
            else if (line.StartsWith(ArgumentsPrefix, StringComparison.Ordinal))
            {
                arguments = Parse(line[ArgumentsPrefix.Length..]);
            }
            else if (line.StartsWith(AnswerPrefix, StringComparison.Ordinal))
            {
                if (id is null || arguments is not { } argumentSchema)
                    throw new InvalidDataException($"{path}: an answer comes before the id and the arguments of its command.");

                string answer = line[AnswerPrefix.Length..];

                schemas[id] = (argumentSchema, answer == "(none)" ? null : Parse(answer));
                id = null;
                arguments = null;
            }
        }

        return new AgentCommandSchemas(schemas);
    }

    /// <summary>
    /// Gets the schemas of a command.
    /// </summary>
    /// <param name="id">The id of the command.</param>
    /// <param name="arguments">The schema of the arguments.</param>
    /// <param name="answer">The schema of the answer, or <see langword="null"/> when the command answers nothing.</param>
    /// <returns>Whether the golden has the command.</returns>
    public bool TryGet(string id, out JsonElement arguments, out JsonElement? answer)
    {
        if (_schemas.TryGetValue(id, out (JsonElement Arguments, JsonElement? Answer) schemas))
        {
            (arguments, answer) = schemas;
            return true;
        }

        (arguments, answer) = (default, null);
        return false;
    }

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);

        return document.RootElement.Clone();
    }
}
