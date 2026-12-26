using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.AgentBridge.Instances;

/// <summary>
/// The relay that an agent starts for one tool of the suite (<c>WadTool.exe --mcp-relay</c>): it speaks MCP with the agent over the standard streams and passes the messages on
/// to the bridge of one running instance of the tool, which the agent can pick while the relay runs.
/// </summary>
/// <remarks>
/// <para>
/// The relay serves two tools of its own beside those of the bridge (<see cref="AgentInstanceRelayTools"/>): one lists the running tools of the suite and one connects the relay
/// to one instance of its tool. The agent therefore needs one entry per tool in its configuration, however many windows run. When exactly one instance of the tool runs, the
/// relay connects to it by itself, the first time the agent needs it, and never again after the agent picked one or the connection ended: a bridge that the user stopped is not
/// reached again unless the agent asks.
/// </para>
/// <para>
/// MCP sends one JSON-RPC message per line. The relay passes every line on unchanged, except the few it answers or completes itself: the handshake (each bridge gets the
/// handshake of the agent when the relay connects to it, and its answer carries the instructions of the bridge and the note that the list of tools can change), the list of
/// tools (the relay adds its two) and the calls of its own tools. When the connection changes, the agent is told that the list of tools changed, and the calls that were still
/// waiting for the old bridge end with an error. When the relay connects by itself after the handshake, the instructions of the bridge, which the agent could not get with the
/// handshake, come with the answer of its next tool call.
/// </para>
/// <para>
/// The agent's messages are handled one after the other; the messages of a bridge are read on a thread of their own. Nothing but MCP is written to the output; what the relay
/// has to say for a person goes to the log, the standard error of the process.
/// </para>
/// </remarks>
public sealed class AgentInstanceRelay
{
    private const int BufferSize = 16 * 1024;
    private const int ParseErrorCode = -32700;
    private const int NoInstanceCode = -32000;
    private const string HandshakeIdPrefix = "tomb-relay-";
    private const string DefaultProtocolVersion = "2025-06-18";

    private static readonly TimeSpan s_connectTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_handshakeTimeout = TimeSpan.FromSeconds(10);
    private static readonly Encoding s_utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions s_jsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly AgentTool _tool;
    private readonly Func<IReadOnlyList<AgentInstance>> _listInstances;
    private readonly Func<string, CancellationToken, Task<Stream>> _connect;
    private readonly TextWriter _log;

    private readonly object _gate = new();
    private readonly SemaphoreSlim _outputLock = new(1, 1);
    private readonly HashSet<string> _failedByItself = new(StringComparer.Ordinal);

    private Stream _output = Stream.Null;
    private Connection? _connection;
    private JsonNode? _initializeParameters;
    private string? _instructionsGiven;
    private string? _instructionsOwed;
    private bool _hasAnsweredInitialize;
    private bool _mayConnectByItself = true;
    private bool _isEnding;
    private long _lastHandshakeId;

    private AgentInstanceRelay(AgentTool tool, Func<IReadOnlyList<AgentInstance>> listInstances, Func<string, CancellationToken, Task<Stream>> connect, TextWriter log)
    {
        _tool = tool;
        _listInstances = listInstances;
        _connect = connect;
        _log = log;
    }

    private enum PendingKind
    {
        Forwarded,
        ToolCall,
        ToolList,
        Handshake
    }

    /// <summary>Creates the relay of a tool over the list of the running instances of the suite and the pipes of their bridges.</summary>
    /// <param name="tool">The tool.</param>
    /// <param name="registry">The list of the running instances.</param>
    /// <param name="log">Receives what the relay has to say for a person.</param>
    /// <returns>The relay.</returns>
    public static AgentInstanceRelay Create(AgentTool tool, AgentInstanceRegistry registry, TextWriter log)
        => new(tool, registry.List, static (bridge, cancellationToken) => AgentBridgePipe.ConnectAsync(bridge, s_connectTimeout, cancellationToken), log);

    /// <summary>Relays until the agent closes its input or the token is canceled.</summary>
    /// <param name="input">The messages of the agent.</param>
    /// <param name="output">Where the messages for the agent go.</param>
    /// <param name="cancellationToken">A token that ends the relay.</param>
    /// <returns><c>0</c>, the exit code of the process: a relay that finds no bridge says so to the agent and goes on.</returns>
    public async Task<int> RunAsync(Stream input, Stream output, CancellationToken cancellationToken = default)
    {
        _output = output;

        using var reader = new StreamReader(input, s_utf8, detectEncodingFromByteOrderMarks: false, BufferSize, leaveOpen: true);

        try
        {
            while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
            {
                if (!string.IsNullOrWhiteSpace(line))
                    await HandleAgentMessageAsync(line, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The relay was asked to end.
        }
        catch (IOException)
        {
            // The agent closed its end of the streams.
        }
        finally
        {
            Connection? last;

            lock (_gate)
            {
                _isEnding = true;
                last = _connection;
                _connection = null;
            }

            if (last is not null)
                await last.DisposeAsync().ConfigureAwait(false);
        }

        return 0;
    }

    private static JsonNode? Parse(string line)
    {
        try
        {
            return JsonNode.Parse(line);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? TextOf(JsonNode? node)
        => node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    private static string KeyOf(JsonNode id)
        => id.ToJsonString(s_jsonOptions);

    private static string Serialize(JsonNode message)
        => message.ToJsonString(s_jsonOptions);

    private static JsonObject ToolText(string text, bool isError)
        => new()
        {
            ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
            ["isError"] = isError
        };

    private Connection? Current
    {
        get
        {
            lock (_gate)
                return _connection;
        }
    }

    private async Task HandleAgentMessageAsync(string line, CancellationToken cancellationToken)
    {
        if (Parse(line) is not JsonObject message)
        {
            // A line that is no single message is the bridge's to answer; without one, the agent gets the error of the protocol.
            if (Current is { } connection)
            {
                await ForwardAsync(connection, line, id: null, PendingKind.Forwarded, cancellationToken).ConfigureAwait(false);

                return;
            }

            var error = new JsonObject { ["code"] = ParseErrorCode, ["message"] = "Parse error" };

            await WriteToAgentAsync(Serialize(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = null, ["error"] = error })).ConfigureAwait(false);

            return;
        }

        string? method = TextOf(message["method"]);
        JsonNode? id = message["id"];

        if (method is null || id is null)
        {
            // A notification, or the answer of the agent to a request of the bridge. Each bridge gets its own "initialized" from the relay.
            if (method != "notifications/initialized" && Current is { } connection)
                await ForwardAsync(connection, line, id: null, PendingKind.Forwarded, cancellationToken).ConfigureAwait(false);

            return;
        }

        switch (method)
        {
            case "initialize":
                await InitializeAsync(id, message["params"], cancellationToken).ConfigureAwait(false);
                break;

            case "tools/list":
                await ListToolsAsync(id, line, message["params"], cancellationToken).ConfigureAwait(false);
                break;

            case "tools/call" when AgentInstanceRelayTools.IsOwn(TextOf(message["params"]?["name"])):
                await CallOwnToolAsync(id, message["params"], cancellationToken).ConfigureAwait(false);
                break;

            case "ping" when Current is null:
                await RespondAsync(id, new JsonObject()).ConfigureAwait(false);
                break;

            default:
                await ForwardRequestAsync(id, method, line, cancellationToken).ConfigureAwait(false);
                break;
        }
    }

    private async Task InitializeAsync(JsonNode id, JsonNode? parameters, CancellationToken cancellationToken)
    {
        _initializeParameters = parameters?.DeepClone() ?? new JsonObject();

        await ConnectByItselfAsync(cancellationToken).ConfigureAwait(false);

        JsonObject result;
        string relayText = AgentInstanceRelayTools.Instructions(_tool);

        if (Current?.InitializeResult is { } bridgeResult)
        {
            result = (JsonObject)bridgeResult.DeepClone();

            string? bridgeText = TextOf(result["instructions"]);

            lock (_gate)
                _instructionsGiven = bridgeText;

            result["instructions"] = bridgeText is null ? relayText : bridgeText + "\n\n" + relayText;
        }
        else
        {
            result = new JsonObject
            {
                ["protocolVersion"] = TextOf(parameters?["protocolVersion"]) ?? DefaultProtocolVersion,
                ["capabilities"] = new JsonObject(),
                ["serverInfo"] = new JsonObject { ["name"] = _tool.Id, ["version"] = "1.0.0" },
                ["instructions"] = relayText + " No " + _tool.DisplayName + " is selected now."
            };
        }

        // The tools change with the instance, so the agent is told to read them again after a switch.
        if (result["capabilities"] is not JsonObject capabilities)
            result["capabilities"] = capabilities = new JsonObject();

        if (capabilities["tools"] is not JsonObject tools)
            capabilities["tools"] = tools = new JsonObject();

        tools["listChanged"] = true;

        await RespondAsync(id, result).ConfigureAwait(false);

        _hasAnsweredInitialize = true;
    }

    private async Task ListToolsAsync(JsonNode id, string line, JsonNode? parameters, CancellationToken cancellationToken)
    {
        await ConnectByItselfAsync(cancellationToken).ConfigureAwait(false);

        // The relay's tools go on the first page; a later page is the bridge's alone.
        bool isFirstPage = TextOf(parameters?["cursor"]) is null;

        if (Current is { } connection)
        {
            await ForwardAsync(connection, line, id, isFirstPage ? PendingKind.ToolList : PendingKind.Forwarded, cancellationToken).ConfigureAwait(false);

            return;
        }

        await RespondAsync(id, new JsonObject { ["tools"] = new JsonArray([.. AgentInstanceRelayTools.Definitions(_tool)]) }).ConfigureAwait(false);
    }

    private async Task ForwardRequestAsync(JsonNode id, string method, string line, CancellationToken cancellationToken)
    {
        await ConnectByItselfAsync(cancellationToken).ConfigureAwait(false);

        bool isToolCall = method == "tools/call";

        if (Current is { } connection)
        {
            await ForwardAsync(connection, line, id, isToolCall ? PendingKind.ToolCall : PendingKind.Forwarded, cancellationToken).ConfigureAwait(false);

            return;
        }

        string text = DescribeMissingInstance();

        // A tool call fails as a tool, so the agent reads the reason as it reads the failure of a command.
        if (isToolCall)
            await RespondAsync(id, ToolText("NoInstance: " + text, isError: true)).ConfigureAwait(false);
        else
            await RespondErrorAsync(id, text).ConfigureAwait(false);
    }

    private async Task CallOwnToolAsync(JsonNode id, JsonNode? parameters, CancellationToken cancellationToken)
    {
        IReadOnlyList<AgentInstance> instances = ReadInstances();

        if (TextOf(parameters?["name"]) == AgentInstanceRelayTools.ListName)
        {
            JsonObject answer = AgentInstanceRelayTools.ListAnswer(_tool, instances, Current?.Instance.Bridge);
            JsonObject listed = ToolText(Serialize(answer), isError: false);

            _ = AddOwedInstructions(listed);

            await RespondAsync(id, listed).ConfigureAwait(false);

            return;
        }

        JsonObject result = await SelectAsync(instances, parameters?["arguments"], cancellationToken).ConfigureAwait(false);

        await RespondAsync(id, result).ConfigureAwait(false);
    }

    private async Task<JsonObject> SelectAsync(IReadOnlyList<AgentInstance> instances, JsonNode? arguments, CancellationToken cancellationToken)
    {
        if (arguments is not JsonObject given || TextOf(given[AgentInstanceRelayTools.InstanceArgument]) is not { Length: > 0 } wanted
            || given.Any(static property => property.Key != AgentInstanceRelayTools.InstanceArgument))
        {
            return ToolText($"InvalidArguments: give \"{AgentInstanceRelayTools.InstanceArgument}\", the instance id from {AgentInstanceRelayTools.ListName}, and nothing else.", isError: true);
        }

        if (instances.FirstOrDefault(instance => instance.Bridge == wanted) is not { } chosen)
            return ToolText($"NotFound: no instance \"{wanted}\" runs now. Call {AgentInstanceRelayTools.ListName} for the running ones.", isError: true);

        if (chosen.ToolId != _tool.Id)
        {
            return ToolText(
                $"Refused: \"{wanted}\" is an instance of {AgentInstanceRelayTools.DisplayNameOf(chosen.ToolId)}, and this server reaches {_tool.DisplayName} only. Use the MCP server "
                    + $"of that tool, named \"{chosen.ToolId}\" in the setup that the suite writes.",
                isError: true);
        }

        _mayConnectByItself = false;

        if (Current is not { } current || current.Instance.Bridge != chosen.Bridge)
        {
            if (await ConnectAsync(chosen, cancellationToken).ConfigureAwait(false) is { } problem)
                return ToolText("Unreachable: " + problem, isError: true);

            await NotifyToolsChangedAsync().ConfigureAwait(false);
        }

        JsonObject answer = AgentInstanceRelayTools.Describe(chosen);
        string? instructions = TextOf(Current?.InitializeResult?["instructions"]);
        bool areNew;

        // The answer gives the instructions of the window, unless the agent has read the same ones already; they are no longer owed to a later answer either way.
        lock (_gate)
        {
            areNew = instructions != _instructionsGiven;
            _instructionsGiven = instructions;
            _instructionsOwed = null;
        }

        answer["instructions"] = areNew ? instructions : null;

        return ToolText(Serialize(answer), isError: false);
    }

    // The relay picks the instance by itself only while the agent has not picked one and no connection has been made: then a single running instance is the obvious choice. A
    // bridge that could not be reached is not tried again by itself, so a call does not wait for it each time.
    private async Task ConnectByItselfAsync(CancellationToken cancellationToken)
    {
        if (!_mayConnectByItself || _initializeParameters is null || Current is not null)
            return;

        AgentInstance[] own = [.. ReadInstances().Where(instance => instance.ToolId == _tool.Id)];

        if (own.Length != 1 || _failedByItself.Contains(own[0].Bridge))
            return;

        if (await ConnectAsync(own[0], cancellationToken).ConfigureAwait(false) is { } problem)
        {
            _failedByItself.Add(own[0].Bridge);
            await LogAsync(problem).ConfigureAwait(false);

            return;
        }

        _mayConnectByItself = false;

        if (!_hasAnsweredInitialize)
            return;

        // The agent made its handshake before this bridge served, so the instructions of the bridge reached it nowhere: they come with the answer of its next tool call.
        lock (_gate)
        {
            string? instructions = TextOf(_connection?.InitializeResult?["instructions"]);

            if (instructions != _instructionsGiven)
                _instructionsOwed = instructions;
        }

        await NotifyToolsChangedAsync().ConfigureAwait(false);
    }

    // Connects to the bridge of an instance and makes the handshake of the agent with it; only then is the old connection closed, so a switch that fails leaves the agent where
    // it was. Returns why the connection failed, or null.
    private async Task<string?> ConnectAsync(AgentInstance instance, CancellationToken cancellationToken)
    {
        string name = DescribeInstance(instance);

        if (_initializeParameters is not { } parameters)
            return "the agent has not made its handshake yet.";

        Stream pipe;

        try
        {
            pipe = await _connect(instance.Bridge, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return $"{name} does not answer: it closed, its agent bridge is off, or every connection is in use.";
        }
        catch (UnauthorizedAccessException)
        {
            return $"the pipe of {name} is not open to the current user, or a process of lower integrity serves it.";
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or ArgumentException)
        {
            return $"{name} closed the connection at once: {exception.Message}";
        }

        var connection = new Connection(instance, pipe);
        var handshake = new TaskCompletionSource<JsonObject?>(TaskCreationOptions.RunContinuationsAsynchronously);
        JsonNode handshakeId = HandshakeIdPrefix + Interlocked.Increment(ref _lastHandshakeId);

        lock (_gate)
            connection.Pending[KeyOf(handshakeId)] = new Pending(PendingKind.Handshake, null, handshake);

        connection.Reading = Task.Run(() => ReadBridgeAsync(connection), CancellationToken.None);

        string? problem = await HandshakeAsync(connection, handshakeId, parameters.DeepClone(), handshake.Task, name, cancellationToken).ConfigureAwait(false);

        if (problem is not null)
        {
            await connection.DisposeAsync().ConfigureAwait(false);

            return problem;
        }

        Connection? previous = null;
        bool hasEnded;

        // A connection whose reader ended after the handshake never becomes the current one: nothing would end it again, and every request sent to it would wait forever.
        lock (_gate)
        {
            hasEnded = connection.HasEnded;

            if (!hasEnded)
            {
                previous = _connection;
                _connection = connection;
            }
        }

        if (hasEnded)
        {
            await connection.DisposeAsync().ConfigureAwait(false);

            return $"{name} closed the connection after the handshake.";
        }

        if (previous is not null)
        {
            previous.EndReason = $"The agent switched to {name} before {DescribeInstance(previous.Instance)} answered.";
            await previous.DisposeAsync().ConfigureAwait(false);
        }

        await LogAsync("Connected to " + name + ".").ConfigureAwait(false);

        return null;
    }

    private async Task<string?> HandshakeAsync(
        Connection connection,
        JsonNode handshakeId,
        JsonNode parameters,
        Task<JsonObject?> answer,
        string name,
        CancellationToken cancellationToken)
    {
        var request = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = handshakeId, ["method"] = "initialize", ["params"] = parameters };

        try
        {
            await connection.WriteAsync(Serialize(request), cancellationToken).ConfigureAwait(false);

            JsonObject? response = await answer.WaitAsync(s_handshakeTimeout, cancellationToken).ConfigureAwait(false);

            if (response?["result"] is not JsonObject result)
                return $"{name} refused the handshake: {TextOf(response?["error"]?["message"]) ?? "no reason given"}.";

            connection.InitializeResult = result;

            await connection.WriteAsync(Serialize(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" }), cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return $"{name} did not answer the handshake in time.";
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return $"{name} closed the connection during the handshake.";
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            return $"{name} closed the connection during the handshake.";
        }

        return null;
    }

    private async Task ForwardAsync(Connection connection, string line, JsonNode? id, PendingKind kind, CancellationToken cancellationToken)
    {
        if (id is not null)
        {
            bool hasEnded;

            lock (_gate)
            {
                hasEnded = connection.HasEnded;

                if (!hasEnded)
                    connection.Pending[KeyOf(id)] = new Pending(kind, id.DeepClone(), null);
            }

            // The connection ended after this request was given to it, and its reader has answered all it will: the request is answered here.
            if (hasEnded)
            {
                await RespondEndedAsync(kind, id, EndReasonOf(connection)).ConfigureAwait(false);

                return;
            }
        }

        try
        {
            await connection.WriteAsync(line, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // The bridge went away under the write: the reader of the connection ends it and answers what still waits, this request included.
            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task ReadBridgeAsync(Connection connection)
    {
        using var reader = new StreamReader(connection.Pipe, s_utf8, detectEncodingFromByteOrderMarks: false, BufferSize, leaveOpen: true);

        try
        {
            while (await reader.ReadLineAsync(connection.Stopping).ConfigureAwait(false) is { } line)
                await HandleBridgeMessageAsync(connection, line).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // The bridge closed the pipe, or the relay closed the connection.
        }

        await connection.Pipe.DisposeAsync().ConfigureAwait(false);
        await EndAsync(connection).ConfigureAwait(false);
    }

    private async Task HandleBridgeMessageAsync(Connection connection, string line)
    {
        if (Parse(line) is JsonObject message && message["method"] is null && message["id"] is { } id)
        {
            Pending? pending;

            lock (_gate)
                connection.Pending.Remove(KeyOf(id), out pending);

            if (pending is { Kind: PendingKind.Handshake, Answer: { } answer })
            {
                answer.TrySetResult(message);

                return;
            }

            if (pending is { Kind: PendingKind.ToolList } && message["result"]?["tools"] is JsonArray tools)
            {
                foreach (JsonObject definition in AgentInstanceRelayTools.Definitions(_tool))
                    tools.Add(definition);

                await WriteToAgentAsync(Serialize(message)).ConfigureAwait(false);

                return;
            }

            if (pending is { Kind: PendingKind.ToolCall } && message["result"] is JsonObject result && AddOwedInstructions(result))
            {
                await WriteToAgentAsync(Serialize(message)).ConfigureAwait(false);

                return;
            }
        }

        await WriteToAgentAsync(line).ConfigureAwait(false);
    }

    // Runs once per connection, when its reader stops: the requests that still wait end with an error, and when the connection was the current one, the agent is told that the
    // tools changed and its next call says that no instance is selected.
    private async Task EndAsync(Connection connection)
    {
        Pending[] waiting;
        bool wasCurrent;

        lock (_gate)
        {
            connection.HasEnded = true;
            waiting = [.. connection.Pending.Values];
            connection.Pending.Clear();
            wasCurrent = _connection == connection;

            if (wasCurrent)
            {
                _connection = null;
                _instructionsOwed = null;
            }
        }

        string reason = EndReasonOf(connection);

        foreach (Pending pending in waiting)
        {
            if (pending.Answer is { } answer)
                answer.TrySetCanceled();
            else if (pending.AgentId is { } agentId)
                await RespondEndedAsync(pending.Kind, agentId, reason).ConfigureAwait(false);
        }

        if (!wasCurrent)
            return;

        await LogAsync($"The connection to {DescribeInstance(connection.Instance)} ended.").ConfigureAwait(false);
        await NotifyToolsChangedAsync().ConfigureAwait(false);
    }

    // Adds the instructions that the agent has not read yet to the answer of a tool call, once.
    private bool AddOwedInstructions(JsonObject toolResult)
    {
        if (toolResult["content"] is not JsonArray content)
            return false;

        string? owed;

        lock (_gate)
        {
            owed = _instructionsOwed;
            _instructionsOwed = null;

            if (owed is not null)
                _instructionsGiven = owed;
        }

        if (owed is null)
            return false;

        string text = $"This server connected to {_tool.DisplayName} after your handshake. Its instructions, which apply to every call from now on:\n\n{owed}";

        content.Add(new JsonObject { ["type"] = "text", ["text"] = text });

        return true;
    }

    private string EndReasonOf(Connection connection)
    {
        return connection.EndReason
            ?? $"The connection to {DescribeInstance(connection.Instance)} ended before it answered: the program closed, its agent bridge was turned off, or the user stopped "
                + "the agents.";
    }

    private IReadOnlyList<AgentInstance> ReadInstances()
    {
        try
        {
            return _listInstances();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A folder that cannot be read lists nothing; the agent is told that no instance runs.
            return [];
        }
    }

    private string DescribeMissingInstance()
    {
        AgentInstance[] running = [.. ReadInstances().Where(instance => instance.ToolId == _tool.Id)];

        if (running.Length == 0)
        {
            return $"No {_tool.DisplayName} with its agent bridge on is running. Ask the user to start {_tool.DisplayName} and turn on its switch for agents, then call "
                + $"{AgentInstanceRelayTools.SelectName}.";
        }

        // The relay does not go to it by itself: it can have another file open than the one before, or the user stopped the agents there.
        if (running.Length == 1)
        {
            return $"No {_tool.DisplayName} is selected. One is running: {DescribeInstance(running[0])}. If that is the right one, call {AgentInstanceRelayTools.SelectName} with "
                + $"\"{AgentInstanceRelayTools.InstanceArgument}\": \"{running[0].Bridge}\", then call this again.";
        }

        return $"No {_tool.DisplayName} is selected; running now: {running.Length}. Call {AgentInstanceRelayTools.ListName} and pick one with {AgentInstanceRelayTools.SelectName}.";
    }

    private string DescribeInstance(AgentInstance instance)
        => instance.Document is { } document
            ? $"{AgentInstanceRelayTools.DisplayNameOf(instance.ToolId)} (process {instance.ProcessId}, {document})"
            : $"{AgentInstanceRelayTools.DisplayNameOf(instance.ToolId)} (process {instance.ProcessId})";

    private Task NotifyToolsChangedAsync()
        => WriteToAgentAsync(Serialize(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/tools/list_changed" }));

    private Task RespondAsync(JsonNode id, JsonNode result)
        => WriteToAgentAsync(Serialize(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone(), ["result"] = result }));

    // A tool call that a closed connection leaves without its answer fails as a tool, as the calls without a connection do; any other request fails in the protocol.
    private Task RespondEndedAsync(PendingKind kind, JsonNode id, string reason)
        => kind == PendingKind.ToolCall ? RespondAsync(id, ToolText("Disconnected: " + reason, isError: true)) : RespondErrorAsync(id, reason);

    private Task RespondErrorAsync(JsonNode id, string message)
    {
        var error = new JsonObject { ["code"] = NoInstanceCode, ["message"] = message };

        return WriteToAgentAsync(Serialize(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone(), ["error"] = error }));
    }

    private async Task WriteToAgentAsync(string line)
    {
        byte[] bytes = s_utf8.GetBytes(line + "\n");

        await _outputLock.WaitAsync().ConfigureAwait(false);

        try
        {
            lock (_gate)
            {
                if (_isEnding)
                    return;
            }

            await _output.WriteAsync(bytes).ConfigureAwait(false);
            await _output.FlushAsync().ConfigureAwait(false);
        }
        finally
        {
            _outputLock.Release();
        }
    }

    private async Task LogAsync(string text)
    {
        try
        {
            await _log.WriteLineAsync(_tool.Id + " relay: " + text).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // Nobody reads the log.
        }
    }

    // A request the relay passed on and waits for: its id as the agent sent it, or the answer that the relay's own handshake waits for.
    private sealed record Pending(PendingKind Kind, JsonNode? AgentId, TaskCompletionSource<JsonObject?>? Answer);

    // The connection to the bridge of one instance. The requests that wait for an answer are read and changed under the gate of the relay.
    private sealed class Connection(AgentInstance instance, Stream pipe) : IAsyncDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly SemaphoreSlim _writeLock = new(1, 1);
        private int _isDisposed;

        public AgentInstance Instance { get; } = instance;

        public Stream Pipe { get; } = pipe;

        public Dictionary<string, Pending> Pending { get; } = new(StringComparer.Ordinal);

        public CancellationToken Stopping => _stop.Token;

        public Task Reading { get; set; } = Task.CompletedTask;

        public JsonObject? InitializeResult { get; set; }

        public string? EndReason { get; set; }

        public bool HasEnded { get; set; }

        public async Task WriteAsync(string line, CancellationToken cancellationToken)
        {
            byte[] bytes = s_utf8.GetBytes(line + "\n");

            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                await Pipe.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await Pipe.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
                return;

            await _stop.CancelAsync().ConfigureAwait(false);
            await Pipe.DisposeAsync().ConfigureAwait(false);

            // The reader ends the connection and answers the requests that still wait; the reader never disposes the connection, so it never waits for itself here.
            await Reading.ConfigureAwait(false);
        }
    }
}
