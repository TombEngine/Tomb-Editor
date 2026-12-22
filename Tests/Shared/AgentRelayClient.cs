using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipelines;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;

namespace TestSupport;

/// <summary>
/// An agent the way an MCP client starts one: a stock MCP client that speaks to the relay of a tool, which finds the running bridges of the tool in the list of the running
/// instances beside the agent settings file of the suite and connects to one over its named pipe. The relay runs in the test process, on in-memory streams in place of the
/// standard input and output that a client gives the relay executable; everything after the relay is the real path of an agent.
/// </summary>
/// <remarks>
/// The bridge must serve before the client connects: the relay then connects to the only instance of its tool by itself during the handshake, as it does for an agent.
/// </remarks>
internal sealed class AgentRelayClient : IAsyncDisposable
{
    private static readonly TimeSpan s_relayEndTimeout = TimeSpan.FromSeconds(10);

    private readonly Pipe _toRelay;
    private readonly CancellationTokenSource _stopRelay;
    private readonly Task<int> _relay;

    private AgentRelayClient(McpClient client, Pipe toRelay, CancellationTokenSource stopRelay, Task<int> relay)
    {
        Client = client;
        _toRelay = toRelay;
        _stopRelay = stopRelay;
        _relay = relay;
    }

    /// <summary>Gets the MCP client.</summary>
    public McpClient Client { get; }

    /// <summary>
    /// Starts the relay of a tool and connects a stock MCP client to it.
    /// </summary>
    /// <param name="tool">The tool whose relay runs, as <c>--mcp-relay</c> of its executable starts it.</param>
    /// <param name="agentSettingsFile">The agent settings file of the suite that the bridges of the test use, beside which they list themselves.</param>
    /// <param name="cancellationToken">A token that ends the handshake.</param>
    /// <returns>The connected client.</returns>
    public static async Task<AgentRelayClient> ConnectAsync(AgentTool tool, string agentSettingsFile, CancellationToken cancellationToken)
    {
        var toRelay = new Pipe();
        var fromRelay = new Pipe();
        var stopRelay = new CancellationTokenSource();
        AgentInstanceRelay relay = AgentInstanceRelay.Create(tool, AgentInstanceRegistry.BesideSettingsFile(agentSettingsFile), TextWriter.Null);
        Task<int> running = Task.Run(() => relay.RunAsync(toRelay.Reader.AsStream(), fromRelay.Writer.AsStream(), stopRelay.Token), CancellationToken.None);

        try
        {
            McpClient client = await McpClient.CreateAsync(new StreamClientTransport(toRelay.Writer.AsStream(), fromRelay.Reader.AsStream()), cancellationToken: cancellationToken);

            return new AgentRelayClient(client, toRelay, stopRelay, running);
        }
        catch
        {
            await stopRelay.CancelAsync();
            stopRelay.Dispose();

            throw;
        }
    }

    /// <summary>Lists the names of the MCP tools that the agent sees: those of the bridge and the two of the relay.</summary>
    /// <param name="cancellationToken">A token that ends the call.</param>
    /// <returns>The names.</returns>
    public async Task<IReadOnlyList<string>> ListToolNamesAsync(CancellationToken cancellationToken)
    {
        IList<McpClientTool> tools = await Client.ListToolsAsync(cancellationToken: cancellationToken);

        return [.. tools.Select(static tool => tool.Name)];
    }

    /// <summary>
    /// Lists every command that the agent can reach, reading every page of <c>list_commands</c>.
    /// </summary>
    /// <param name="cancellationToken">A token that ends the calls.</param>
    /// <returns>The commands, in the order of the list.</returns>
    public async Task<IReadOnlyList<ListedCommand>> ListCommandsAsync(CancellationToken cancellationToken)
    {
        var commands = new List<ListedCommand>();
        int? offset = 0;

        while (offset is int next)
        {
            AgentAnswer page = await CallAsync("list_commands", $$"""{"offset":{{next}}}""", cancellationToken);

            Assert.IsFalse(page.IsError, page.Text);

            offset = null;

            foreach (string line in page.Text.Split('\n'))
            {
                string[] cells = line.Split(" | ");

                if (cells.Length >= 2)
                    commands.Add(new ListedCommand(cells[0].Trim(), cells[1].Trim()));
                else if (line.StartsWith("Pass offset ", StringComparison.Ordinal))
                    offset = int.Parse(line["Pass offset ".Length..].Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        return commands;
    }

    /// <summary>Runs a query through <c>query_command</c>, which runs nothing but a query.</summary>
    /// <param name="id">The id of the command.</param>
    /// <param name="argumentsJson">The arguments as a JSON object.</param>
    /// <param name="cancellationToken">A token that ends the call.</param>
    /// <returns>The answer.</returns>
    public Task<AgentAnswer> QueryAsync(string id, string argumentsJson, CancellationToken cancellationToken)
        => CallAsync("query_command", $$"""{"id":{{JsonSerializer.Serialize(id)}},"arguments":{{argumentsJson}}}""", cancellationToken);

    /// <summary>Runs a command through <c>run_command</c>.</summary>
    /// <param name="id">The id of the command.</param>
    /// <param name="argumentsJson">The arguments as a JSON object.</param>
    /// <param name="cancellationToken">A token that ends the call.</param>
    /// <returns>The answer.</returns>
    public Task<AgentAnswer> RunAsync(string id, string argumentsJson, CancellationToken cancellationToken)
        => CallAsync("run_command", $$"""{"id":{{JsonSerializer.Serialize(id)}},"arguments":{{argumentsJson}}}""", cancellationToken);

    /// <summary>Calls an MCP tool.</summary>
    /// <param name="tool">The name of the tool.</param>
    /// <param name="argumentsJson">The arguments as a JSON object.</param>
    /// <param name="cancellationToken">A token that ends the call.</param>
    /// <returns>The answer.</returns>
    public async Task<AgentAnswer> CallAsync(string tool, string argumentsJson, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(argumentsJson);

        var arguments = document.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());
        CallToolResult result = await Client.CallToolAsync(new CallToolRequestParams { Name = tool, Arguments = arguments }, cancellationToken);
        string text = result.Content.Count > 0 && result.Content[0] is TextContentBlock block ? block.Text : string.Empty;

        return new AgentAnswer(result.IsError is true, text);
    }

    /// <summary>Closes the client and the input of the relay, which then ends.</summary>
    /// <returns>A task that completes when the relay has ended.</returns>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await Client.DisposeAsync();
            await _toRelay.Writer.CompleteAsync();
            _ = await _relay.WaitAsync(s_relayEndTimeout);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException or IOException)
        {
            // A relay that does not end by itself is stopped below; what a test checks is behind it.
        }
        finally
        {
            await _stopRelay.CancelAsync();
            _stopRelay.Dispose();
        }
    }
}

/// <summary>One line of <c>list_commands</c>: the id of a command and its kind as an agent reads it (<c>query</c> or <c>action</c>).</summary>
/// <param name="Id">The id of the command.</param>
/// <param name="Kind">The kind of the command.</param>
internal sealed record ListedCommand(string Id, string Kind);

/// <summary>The answer of a tool call: whether it is an error and its first text block, which holds the JSON answer of a command or the outcome and message of a failure.</summary>
/// <param name="IsError">Whether the call failed.</param>
/// <param name="Text">The text of the answer.</param>
internal sealed record AgentAnswer(bool IsError, string Text)
{
    /// <summary>Reads the text of a successful answer as JSON.</summary>
    /// <returns>The root of the JSON answer.</returns>
    public JsonElement Json()
    {
        Assert.IsFalse(IsError, Text);

        using var document = JsonDocument.Parse(Text);

        return document.RootElement.Clone();
    }
}
