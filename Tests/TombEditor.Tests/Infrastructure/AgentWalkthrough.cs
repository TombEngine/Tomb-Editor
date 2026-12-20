using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// A walkthrough of the agent commands, read from a Markdown document. Each call is a fenced block whose info string is <c>json run_command</c>
/// and whose text is the input of the <c>run_command</c> tool of the MCP server: <c>{"id": ..., "arguments": {...}}</c>. The word <c>asks</c>
/// after <c>run_command</c> marks a call that Auto mode asks the user about. A block whose info string is <c>json answer</c> right after a call
/// holds a part of what the command answers (<see cref="JsonSubset"/>).
/// </summary>
/// <remarks>
/// Paths that depend on the machine are written as placeholders in angle brackets inside the JSON strings, such as
/// <c>"&lt;level folder&gt;/FirstLevel.prj2"</c>; <see cref="WalkthroughCall.ReadArguments"/> puts the values of a run in their place.
/// </remarks>
internal sealed partial class AgentWalkthrough
{
    /// <summary>The word of the info string that marks a call.</summary>
    public const string CallTag = "run_command";

    /// <summary>The word after <see cref="CallTag"/> that marks a call that Auto mode asks the user about.</summary>
    public const string AsksTag = "asks";

    /// <summary>The word of the info string that marks the answer of the call before it.</summary>
    public const string AnswerTag = "answer";

    private AgentWalkthrough(IReadOnlyList<WalkthroughCall> calls)
        => Calls = calls;

    /// <summary>Gets the calls, in the order of the document.</summary>
    public IReadOnlyList<WalkthroughCall> Calls { get; }

    /// <summary>
    /// Reads a walkthrough document.
    /// </summary>
    /// <param name="path">The full path of the Markdown file.</param>
    /// <returns>The walkthrough.</returns>
    /// <exception cref="InvalidDataException">A block is not closed, a call is not valid JSON or has no id, or an answer follows no call.</exception>
    public static AgentWalkthrough Read(string path)
    {
        string[] lines = File.ReadAllLines(path);
        var calls = new List<WalkthroughCall>();

        for (int index = 0; index < lines.Length; index++)
        {
            string[] info = lines[index].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (info.Length < 2 || info[0] != "```json")
                continue;

            int start = index + 1;
            int end = Array.FindIndex(lines, start, line => line.Trim() == "```");

            if (end < 0)
                throw new InvalidDataException($"{path}, line {start}: the block is not closed.");

            string text = string.Join("\n", lines[start..end]);

            if (info[1] == CallTag)
            {
                calls.Add(WalkthroughCall.Parse(path, start, text, asks: info.Skip(2).Contains(AsksTag)));
            }
            else if (info[1] == AnswerTag)
            {
                if (calls.Count == 0 || calls[^1].AnswerText is not null)
                    throw new InvalidDataException($"{path}, line {start}: an answer follows no call, or a call has two answers.");

                calls[^1] = calls[^1] with { AnswerText = text, AnswerLine = start };
            }

            index = end;
        }

        return new AgentWalkthrough(calls);
    }

    /// <summary>
    /// Puts the values of a run in place of the placeholders of a JSON text.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="values">The value of each placeholder, by its name without the angle brackets.</param>
    /// <returns>The text with the values, escaped as JSON string text.</returns>
    /// <exception cref="KeyNotFoundException">The text has a placeholder that the values lack.</exception>
    public static string Fill(string json, IReadOnlyDictionary<string, string> values)
    {
        return PlaceholderPattern().Replace(json, match =>
        {
            string name = match.Groups[1].Value;

            if (!values.TryGetValue(name, out string? value))
                throw new KeyNotFoundException($"The walkthrough has the placeholder <{name}>, which the run gives no value.");

            // The value goes inside a JSON string: escape it as JSON would, without the quotes.
            return JsonSerializer.Serialize(value)[1..^1];
        });
    }

    /// <summary>Gets the names of the placeholders of a JSON text.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The names, without the angle brackets.</returns>
    public static IEnumerable<string> PlaceholdersOf(string json)
        => PlaceholderPattern().Matches(json).Select(match => match.Groups[1].Value);

    [GeneratedRegex("<([a-z][a-z ]*)>")]
    private static partial Regex PlaceholderPattern();
}

/// <summary>
/// One call of a walkthrough.
/// </summary>
/// <param name="Line">The line of the document where the JSON of the call starts, from 1.</param>
/// <param name="Id">The id of the command.</param>
/// <param name="Text">The JSON text of the call, with its placeholders.</param>
/// <param name="Asks">Whether the document says that Auto mode asks the user before the call.</param>
/// <param name="AnswerText">The JSON text of the part of the answer that the document shows, or <see langword="null"/> for none.</param>
/// <param name="AnswerLine">The line of the document where the answer starts, or 0 for none.</param>
internal sealed record WalkthroughCall(int Line, string Id, string Text, bool Asks, string? AnswerText = null, int AnswerLine = 0)
{
    /// <summary>Gets where the call is, for the messages of a test.</summary>
    public string Where
        => $"{Id} (line {Line})";

    /// <summary>
    /// Reads the arguments of the call with the values of a run in place of the placeholders.
    /// </summary>
    /// <param name="values">The value of each placeholder.</param>
    /// <returns>The JSON text of the arguments, or <see langword="null"/> when the call has none.</returns>
    public string? ReadArguments(IReadOnlyDictionary<string, string> values)
    {
        using var document = JsonDocument.Parse(AgentWalkthrough.Fill(Text, values));

        return document.RootElement.TryGetProperty("arguments", out JsonElement arguments) ? arguments.GetRawText() : null;
    }

    /// <summary>
    /// Reads a call block.
    /// </summary>
    /// <param name="path">The document, for the messages.</param>
    /// <param name="line">The line where the JSON starts.</param>
    /// <param name="text">The JSON text.</param>
    /// <param name="asks">Whether the block is marked as a call that Auto mode asks about.</param>
    /// <returns>The call.</returns>
    /// <exception cref="InvalidDataException">The text is not a JSON object with a string id, or has other properties than id and arguments.</exception>
    public static WalkthroughCall Parse(string path, int line, string text, bool asks)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            JsonElement root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("id", out JsonElement id) || id.ValueKind != JsonValueKind.String || id.GetString() is not { } commandId)
                throw new InvalidDataException($"{path}, line {line}: a call is an object with the id of the command.");

            if (root.EnumerateObject().Any(property => property.Name is not ("id" or "arguments")))
                throw new InvalidDataException($"{path}, line {line}: a call has only an id and arguments, as the run_command tool takes them.");

            return new WalkthroughCall(line, commandId, text, asks);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{path}, line {line}: the call is not valid JSON: {exception.Message}", exception);
        }
    }
}
