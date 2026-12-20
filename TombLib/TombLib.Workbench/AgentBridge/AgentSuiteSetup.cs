using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// Writes the configuration entries of the common AI agents (MCP clients) for every tool of the suite at once: one server entry for each tool, which starts the executable of
/// the tool with the arguments of its relay, so the agent reaches the running tool through its bridge.
/// </summary>
/// <remarks>
/// <para>
/// The entries name the executables of one folder of the suite, so they work for every tool whether it runs or not; an agent that calls a tool that is closed, or whose
/// switch is off, is told that nobody listens. A tool that cannot serve an agent yet (<see cref="AgentTool.IsAvailable"/>) is left out, because its executable would
/// open a window instead of relaying.
/// </para>
/// <para>
/// The formats belong to the agents and can change, so the text is a suggestion and the documentation of the agent stays the authority.
/// </para>
/// </remarks>
public static class AgentSuiteSetup
{
    /// <summary>
    /// Writes the setup text for the tools of a folder.
    /// </summary>
    /// <param name="programFolder">The folder that holds the executables of the suite.</param>
    /// <param name="tools">The tools to set up, each with the arguments of its relay; the ones that are not available are left out.</param>
    /// <returns>The text: a section for each agent, with where the text goes and the text itself.</returns>
    public static string Create(string programFolder, IEnumerable<AgentTool> tools)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(programFolder);

        (string Name, string Executable, IReadOnlyList<string> Arguments)[] servers =
            [.. tools.Where(static tool => tool.IsAvailable).Select(tool => (tool.Id, Path.Combine(programFolder, tool.ExecutableName), tool.RelayArguments))];
        var text = new StringBuilder();

        AppendSection(text, "Claude Code, Cursor and other clients - .mcp.json of the project, or the mcpServers of the client", WriteJson(servers, "mcpServers", withType: false));
        AppendSection(text, "Visual Studio Code - .vscode/mcp.json", WriteJson(servers, "servers", withType: true));
        AppendSection(text, "Codex - ~/.codex/config.toml", WriteToml(servers));
        AppendSection(text, "Claude Code - run in a terminal", WriteCommandLines(servers));

        return text.ToString().TrimEnd() + Environment.NewLine;
    }

    private static void AppendSection(StringBuilder text, string title, string body)
        => text.Append("# ").AppendLine(title).AppendLine(body.TrimEnd()).AppendLine();

    private static string WriteJson((string Name, string Executable, IReadOnlyList<string> Arguments)[] servers, string rootName, bool withType)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject(rootName);

            foreach ((string name, string executable, IReadOnlyList<string> arguments) in servers)
            {
                writer.WriteStartObject(name);

                if (withType)
                    writer.WriteString("type", "stdio");

                writer.WriteString("command", executable);
                writer.WriteStartArray("args");

                foreach (string argument in arguments)
                    writer.WriteStringValue(argument);

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string WriteToml((string Name, string Executable, IReadOnlyList<string> Arguments)[] servers)
    {
        var text = new StringBuilder();

        foreach ((string name, string executable, IReadOnlyList<string> arguments) in servers)
        {
            text.Append("[mcp_servers.").Append(name).AppendLine("]");
            text.Append("command = ").AppendLine(TomlString(executable));
            text.Append("args = [").Append(string.Join(", ", arguments.Select(TomlString))).AppendLine("]");
            text.AppendLine();
        }

        return text.ToString();
    }

    // A literal string keeps the backslashes of a Windows path as they are; a path with a single quote or a line break needs the escaped form.
    private static string TomlString(string value)
    {
        if (!value.Contains('\'') && !value.Contains('\n') && !value.Contains('\r'))
            return "'" + value + "'";

        var text = new StringBuilder("\"");

        foreach (char character in value)
        {
            _ = character switch
            {
                '\\' => text.Append(@"\\"),
                '"' => text.Append("\\\""),
                '\n' => text.Append(@"\n"),
                '\r' => text.Append(@"\r"),
                '\t' => text.Append(@"\t"),
                _ => text.Append(character)
            };
        }

        return text.Append('"').ToString();
    }

    private static string WriteCommandLines((string Name, string Executable, IReadOnlyList<string> Arguments)[] servers)
    {
        var text = new StringBuilder();

        foreach ((string name, string executable, IReadOnlyList<string> arguments) in servers)
            text.Append("claude mcp add ").Append(name).Append(" -- ").Append(QuoteArgument(executable)).Append(' ').AppendLine(string.Join(' ', arguments.Select(QuoteArgument)));

        return text.ToString();
    }

    // PowerShell and the shells of Windows read a double-quoted path with spaces as one argument; a quote inside is doubled for PowerShell.
    private static string QuoteArgument(string value)
    {
        bool needsQuotes = value.Any(static character => char.IsWhiteSpace(character) || character is '"' or '\'' or '&' or '(' or ')' or ';' or '`' or '$');

        return needsQuotes ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : value;
    }
}
