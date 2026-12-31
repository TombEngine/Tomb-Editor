using System.IO.Pipes;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.UserPipes;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// A command host with a few commands, an agent bridge on a pipe of its own, a prompt a test answers, and a stock MCP client that
/// connects the way an agent does through the relay.
/// </summary>
internal sealed class AgentBridgeTestKit : IAsyncDisposable
{
    // The prefix that the library gives the pipe of the bridge, which that package keeps internal.
    private const string PipePrefix = "nmcp";

    private readonly List<(McpClient Client, NamedPipeClientStream Pipe)> _clients = [];

    public AgentBridgeTestKit(AgentAllowRule? rule = null, bool withPrompt = true, AgentBridgeOptions? options = null, bool withDispatcher = true, Func<string, bool>? cannotBeUndone = null)
    {
        Name = $"t{Guid.NewGuid():N}"[..20];
        Commands = new CommandHost(new CommandHostOptions { Dispatcher = withDispatcher ? InlineUiDispatcher.Instance : null, CannotBeUndone = cannotBeUndone });

        Commands.Register(
            "test",
            [
                CommandDescriptor.Create<string>("doc.read", CommandKind.Query, (_, _) => Count("doc.read", "the text")).WithTitle("Read Document").WithDescription("Reads the active document."),
                Action("edit.insert", "Insert Text"),
                Action("build.run", "Build"),
                Action("file.delete", "Delete File"),
                CommandDescriptor.CreateWithoutResult("palette.commands", CommandKind.Interactive, (_, _) => Count("palette.commands")).WithTitle("Show All Commands"),
                Action("agent.stop", "Stop the Bridge")
            ]);

        Prompt = new FakePrompt();
        Host = new AgentBridgeHost(
            Commands,
            rule ?? new AgentAllowRule(["doc.read", "edit.insert", "build.run", "palette.commands"]),
            withPrompt ? Prompt : null,
            (options ?? new AgentBridgeOptions()) with { Name = Name, RefusalCooldown = TimeSpan.Zero });
    }

    public string Name { get; }

    public CommandHost Commands { get; }

    public AgentBridgeHost Host { get; }

    public FakePrompt Prompt { get; }

    public Dictionary<string, int> Runs { get; } = [];

    public string PipeName => UserPipeOperations.PipeName(PipePrefix, Name);

    public async Task<McpClient> ConnectAsync()
    {
        NamedPipeClientStream pipe = UserPipeOperations.CreateClient(PipeName);

        await pipe.ConnectAsync(5000);

        McpClient client = await McpClient.CreateAsync(new StreamClientTransport(pipe, pipe));

        _clients.Add((client, pipe));

        return client;
    }

    public static async Task<CallToolResult> CallAsync(McpClient client, string tool, string argumentsJson = "{}")
    {
        using var document = JsonDocument.Parse(argumentsJson);

        var arguments = document.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());

        return await client.CallToolAsync(new CallToolRequestParams { Name = tool, Arguments = arguments });
    }

    public static string TextOf(CallToolResult result)
        => ((TextContentBlock)result.Content[0]).Text;

    public int RunsOf(string id)
        => Runs.GetValueOrDefault(id);

    public async ValueTask DisposeAsync()
    {
        foreach ((McpClient client, NamedPipeClientStream pipe) in _clients)
        {
            try
            {
                await client.DisposeAsync();
                await pipe.DisposeAsync();
            }
            catch (Exception)
            {
                // The bridge may have stopped under a test that checks what a client sees then.
            }
        }

        await Host.DisposeAsync();
        Commands.Dispose();
    }

    private CommandDescriptor Action(string id, string title)
        => CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, (_, _) => Count(id)).WithTitle(title);

    private Task Count(string id)
    {
        lock (Runs)
            Runs[id] = Runs.GetValueOrDefault(id) + 1;

        return Task.CompletedTask;
    }

    private Task<string> Count(string id, string answer)
    {
        Count(id);

        return Task.FromResult(answer);
    }

    /// <summary>An approval prompt a test answers.</summary>
    internal sealed class FakePrompt : IAgentApprovalPrompt
    {
        public Func<AgentApprovalRequest, CancellationToken, Task<AgentApprovalDecision>> Answer { get; set; }
            = static (_, _) => Task.FromResult(AgentApprovalDecision.Deny);

        public List<AgentApprovalRequest> Requests { get; } = [];

        public Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
        {
            lock (Requests)
                Requests.Add(request);

            return Answer(request, cancellationToken);
        }
    }
}
