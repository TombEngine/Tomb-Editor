using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Commands.Mcp;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The agent bridge of the workbench: an MCP server that serves an explicit list of commands to a local AI agent, off until the
/// user turns it on and asking the user before an agent runs a command.
/// </summary>
/// <remarks>
/// <para>
/// The security rules, which are the host's and the library's together:
/// </para>
/// <list type="bullet">
/// <item><description>It is off by default. Nothing starts it but <see cref="Start"/>, which the settings page and the commands of the
/// user call; registering the host in the service collection starts nothing.</description></item>
/// <item><description>It listens on a named pipe of the current user (the library derives the pipe name from <see cref="AgentBridgeOptions.Name"/>
/// and the user, allows that user alone and refuses network logons). It opens no TCP port and no HTTP listener, so a web page or another machine
/// cannot reach it; the architecture tests keep the networking assemblies out of the workbench. While it serves, it enters itself in the list of the running instances
/// (<see cref="AgentBridgeOptions.Listing"/>), so the relay of an agent can tell the windows of a tool apart and connect to the one the agent picks; the list names pipes and
/// grants nothing.</description></item>
/// <item><description>The reach is the <see cref="AgentAllowRule"/>, an explicit list of command ids with no default, which the host
/// reads on every call, so a change of the list applies at once. A command that is not listed is neither shown nor runnable, and the
/// commands that control the bridge can never be listed. Interactive commands and presets are refused by the library.</description></item>
/// <item><description>Unless the mode of the tool runs it without a question, the user is asked before the first run of each listed action in a session (<see cref="IAgentApprovalPrompt"/>).
/// A call that the tool describes (<see cref="AgentBridgeOptions.DescribeCall"/>) shows what it would do now, such as the program that it starts, and an approval for the session covers that alone.
/// The bridge does not start without a prompt. A missing answer, an exception and a refusal all end the call as refused. A query only reads, so it never asks: the
/// switch that started the bridge and the rule are its approval. The mode of the tool (<see cref="AgentBridgeOptions.RunsWithoutAsking"/>) runs some or all listed actions
/// without a question too, and the answer "allow all" of the prompt runs every listed action until an agent connects or leaves. Commands run on the UI thread, so the
/// command host needs a dispatcher: the bridge does not start without one either.</description></item>
/// <item><description>The agent runs through a runner of its own, so <see cref="AgentCommandRunCompleted"/> is the trail of what the agent did, apart from
/// the keys and the menus. Each run is logged.</description></item>
/// <item><description>When the tool keeps an undo history that can take a batch back (<see cref="CommandHost.AddBatchUndoSource"/>), the library offers the tool <c>run_batch</c>,
/// which runs several listed commands as one undo step that is kept whole or not at all. Every command of a batch passes the same rule, approval and gate as a call of its own;
/// the user is asked once for the batch, with every command of it in the question (<see cref="AgentApprovalRequest.Batch"/>), and the batch passes
/// <see cref="AgentBridgeOptions.BeginBatch"/> before its step opens.</description></item>
/// </list>
/// <para>
/// The events are raised on the calling thread or on thread-pool threads, so a handler that shows anything marshals to the UI thread. The approval prompt is
/// called on the thread that runs command handlers, which is the UI thread because the bridge starts only over a command host that has a dispatcher.
/// </para>
/// <para>
/// The host is disposable both ways, because a container refuses to dispose a service that is only <see cref="IAsyncDisposable"/> when
/// the provider or scope is disposed synchronously. Prefer <see cref="DisposeAsync"/>: <see cref="Dispose"/> blocks the calling thread
/// until the server has stopped.
/// </para>
/// <para>
/// The texts for the user (why the bridge did not start) are the studio's: <see cref="AgentBridgeStartResult"/> carries an outcome,
/// and the studio words the sentence from its string table.
/// </para>
/// </remarks>
public sealed partial class AgentBridgeHost : IAsyncDisposable, IDisposable
{
    private const int MaxArgumentsTextLength = 800;

    // A batch holds up to a hundred commands, so each of them shows a shorter part of its arguments in the question.
    private const int MaxBatchArgumentsTextLength = 200;

    private readonly CommandHost _commands;
    private readonly AgentBridgeOptions _options;
    private readonly IAgentApprovalPrompt? _prompt;
    private readonly ILogger _logger;
    private readonly object _gate = new();

    private readonly HashSet<string> _allowAllClients = new(StringComparer.Ordinal);

    // The calls of the commands that the tool describes (AgentBridgeOptions.DescribeCall) which the user allowed for the session, by what they did then. The library remembers an approval by the
    // command alone, which would cover another program or another file later, so it never holds one of these.
    private readonly HashSet<(string ClientName, string CommandId, string? Effect)> _allowedCalls = [];

    // The answer of the user to the question about a batch, which covers the other commands of the same batch; the library asks about each of them in turn.
    private readonly ConditionalWeakTable<CommandBatchRequest, BatchApproval> _batchApprovals = [];

    // The first command of a call that no batch can hold. The library resolves every command of a batch through the rule in the flow of the call, before it asks the user and
    // before the step of the batch opens, so both know of it by then. Each call has a flow of its own, so a call never sees the command of another.
    private readonly AsyncLocal<CommandDescriptor?> _keptOutOfBatches = new();

    private AgentAllowRule _allowRule;
    private CommandMcpServer? _server;
    private CommandRunner? _runner;
    private Task _stopTask = Task.CompletedTask;
    private int _connectedAgents;
    private string? _activeCommandTitle;
    private string? _document;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentBridgeHost"/> class. The bridge is not started.
    /// </summary>
    /// <param name="commands">The command host whose catalog the agent reaches, narrowed by the rule.</param>
    /// <param name="allowRule">The commands an agent may reach. There is no default: <see cref="AgentAllowRule.None"/> is a choice.</param>
    /// <param name="prompt">Asks the user before an agent runs a command, or <see langword="null"/>, in which case <see cref="Start"/> refuses.</param>
    /// <param name="options">The name, instructions and time limits, or <see langword="null"/> for the defaults.</param>
    /// <param name="logger">Receives the agent runs and the failures of the bridge, or <see langword="null"/> to log nowhere.</param>
    public AgentBridgeHost(
        CommandHost commands,
        AgentAllowRule allowRule,
        IAgentApprovalPrompt? prompt,
        AgentBridgeOptions? options = null,
        ILogger<AgentBridgeHost>? logger = null)
    {
        _commands = commands;
        _allowRule = allowRule;
        _prompt = prompt;
        _options = options ?? new AgentBridgeOptions();
        _logger = logger ?? NullLogger<AgentBridgeHost>.Instance;
    }

    /// <summary>Gets a value indicating whether the bridge serves its pipe now.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_gate)
                return _server is not null;
        }
    }

    /// <summary>Gets the name the running bridge was started with, or <see langword="null"/> while it is off.</summary>
    public string? Name
    {
        get
        {
            lock (_gate)
                return _server?.Name;
        }
    }

    /// <summary>Gets the number of agents that are connected now.</summary>
    public int ConnectedAgents => Volatile.Read(ref _connectedAgents);

    /// <summary>
    /// Gets the title of the action that an agent is running now, or <see langword="null"/> while no action of an agent runs. One action runs at a time; a query is not
    /// counted, because it changes nothing and ends at once. During a batch it is the title of the command that runs, and the title of the batch between its commands.
    /// </summary>
    public string? ActiveCommandTitle => Volatile.Read(ref _activeCommandTitle);

    /// <summary>
    /// Gets or sets the commands an agent may reach. A change applies to the next call of a running bridge.
    /// </summary>
    public AgentAllowRule AllowRule
    {
        get => Volatile.Read(ref _allowRule);
        set
        {
            Volatile.Write(ref _allowRule, value);
        }
    }

    /// <summary>
    /// Gets or sets the full path of the file or the project folder that the tool has open, or <see langword="null"/> for none, which the list of the running instances shows
    /// so that an agent can tell two windows of the tool apart (<see cref="AgentBridgeOptions.Listing"/>). A change rewrites the entry of a running bridge at once.
    /// </summary>
    public string? Document
    {
        get
        {
            lock (_gate)
                return _document;
        }
        set
        {
            lock (_gate)
            {
                if (string.Equals(_document, value, StringComparison.Ordinal))
                    return;

                _document = value;

                if (_server is { } server)
                    PublishListing(server.Name);
            }
        }
    }

    /// <summary>
    /// Raised when the bridge starts or stops, an agent connects or leaves, or an action of an agent starts or ends, on the thread that changed it or a thread-pool thread.
    /// </summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised once for every run an agent started, whatever the outcome, on the thread the runner raises it on.</summary>
    public event EventHandler<CommandRunCompletedEventArgs>? AgentCommandRunCompleted;

    /// <summary>
    /// Raised when the bridge stopped serving after an unexpected error, which it also logs. The host stops the bridge itself; the user
    /// starts it again.
    /// </summary>
    public event EventHandler<ErrorEventArgs>? Faulted;

    /// <summary>
    /// Starts the bridge. Nothing is served unless this returns a running outcome.
    /// </summary>
    /// <returns>How the attempt ended, with the technical detail when the bridge did not start for a reason the system reports.</returns>
    public AgentBridgeStartResult Start()
    {
        AgentBridgeStartResult result = StartCore();

        if (result.Outcome is AgentBridgeStartOutcome.Started)
            StateChanged?.Invoke(this, EventArgs.Empty);

        return result;
    }

    /// <summary>
    /// Stops the bridge: no new agent connects, the sessions end and the commands an agent started are canceled.
    /// </summary>
    /// <returns>A task that completes when the bridge has stopped, or at once when it was off.</returns>
    public Task StopAsync()
    {
        lock (_gate)
        {
            if (_server is { } server)
            {
                // The entry goes first, so a relay that reads the list meanwhile no longer offers a bridge that is closing.
                WithdrawListing(server.Name);

                _stopTask = StopCoreAsync(server, _runner);
                _server = null;
                _runner = null;
            }

            return _stopTask;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
        }

        await StopAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Stops the bridge and waits for it, for a container that is disposed synchronously. Prefer <see cref="DisposeAsync"/>.
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
        }

        // The stop runs on a pool thread, so a UI synchronization context cannot deadlock it.
        Task.Run(StopAsync).GetAwaiter().GetResult();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The agent bridge started on the name {Name}.")]
    private static partial void LogStarted(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "The agent bridge stopped.")]
    private static partial void LogStopped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "An agent ran {Request}: {Outcome}.")]
    private static partial void LogAgentRan(ILogger logger, string request, CommandRunOutcome outcome);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent bridge could not stop cleanly.")]
    private static partial void LogStopFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent bridge could not start.")]
    private static partial void LogStartFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent bridge {Name} could not write its entry in the list of the running instances; the relay of an agent will not find it.")]
    private static partial void LogNotListed(ILogger logger, string name, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent bridge {Name} could not remove its entry from the list of the running instances; the relay of an agent skips it once the process ends.")]
    private static partial void LogNotWithdrawn(ILogger logger, string name, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The agent bridge stopped serving after an unexpected error.")]
    private static partial void LogFaulted(ILogger logger, Exception exception);

    private static string? FormatArguments(JsonElement? arguments, int maxLength = MaxArgumentsTextLength)
    {
        if (arguments is not { ValueKind: not (JsonValueKind.Undefined or JsonValueKind.Null) } value)
            return null;

        string text = value.GetRawText();

        return text.Length > maxLength ? text[..maxLength] + "..." : text;
    }

    private AgentBridgeStartResult StartCore()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            if (_server is not null)
                return new AgentBridgeStartResult(AgentBridgeStartOutcome.AlreadyRunning);

            if (!_stopTask.IsCompleted)
                return new AgentBridgeStartResult(AgentBridgeStartOutcome.StillStopping);

            if (_prompt is null)
                return new AgentBridgeStartResult(AgentBridgeStartOutcome.NoApprovalPrompt);

            if (!_commands.HasDispatcher)
                return new AgentBridgeStartResult(AgentBridgeStartOutcome.NoUiDispatcher);

            CommandRunner runner = _commands.CreateRunner(BeginAgentRun, BeginAgentBatch);
            ForgetApprovals();

            try
            {
                var serverOptions = new CommandMcpServerOptions
                {
                    Instructions = _options.Instructions,
                    ApprovalTimeout = _options.ApprovalTimeout,
                    RefusalCooldown = _options.RefusalCooldown,
                    ApproveAsync = AskAsync
                };

                CommandMcpServer server = CommandMcpServer.Start(_options.Name, runner, IsExposed, serverOptions, _logger);

                server.AgentConnected += HandleAgentConnected;
                server.AgentDisconnected += HandleAgentDisconnected;
                server.AcceptLoopStopped += HandleAcceptLoopStopped;
                runner.CommandRunCompleted += HandleAgentCommandRunCompleted;

                _runner = runner;
                _server = server;

                LogStarted(_logger, server.Name);
                PublishListing(server.Name);

                return new AgentBridgeStartResult(AgentBridgeStartOutcome.Started);
            }
            catch (ArgumentOutOfRangeException exception)
            {
                return new AgentBridgeStartResult(AgentBridgeStartOutcome.InvalidOptions, exception.Message);
            }
            catch (ArgumentException exception)
            {
                return new AgentBridgeStartResult(AgentBridgeStartOutcome.InvalidName, exception.Message);
            }
            catch (IOException exception)
            {
                // Start refuses a name that another process serves, or whose pipe belongs to another user, as an IOException.
                return new AgentBridgeStartResult(AgentBridgeStartOutcome.NameInUse, exception.Message);
            }
            catch (Exception exception)
            {
                LogStartFailed(_logger, exception);

                return new AgentBridgeStartResult(AgentBridgeStartOutcome.Failed, exception.Message);
            }
        }
    }

    private async Task StopCoreAsync(CommandMcpServer server, CommandRunner? runner)
    {
        await server.DisposeAsync().ConfigureAwait(false);

        if (runner is not null)
            runner.CommandRunCompleted -= HandleAgentCommandRunCompleted;

        lock (_gate)
            ForgetApprovals();

        Volatile.Write(ref _connectedAgents, 0);
        Volatile.Write(ref _activeCommandTitle, null);
        LogStopped(_logger);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    // Called under the gate, so an entry is never written after the bridge has withdrawn it. The list is a guide for the relays: a bridge that cannot write it still serves.
    private void PublishListing(string name)
    {
        if (_options.Listing is not { } listing)
            return;

        try
        {
            listing.Registry.Publish(AgentInstance.OfCurrentProcess(name, listing.ToolId, _document));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogNotListed(_logger, name, exception);
        }
    }

    private void WithdrawListing(string name)
    {
        if (_options.Listing is not { } listing)
            return;

        try
        {
            listing.Registry.Withdraw(name);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogNotWithdrawn(_logger, name, exception);
        }
    }

    // Runs on a bridge thread, once for each listed command and each call, so it reads no UI state.
    private bool IsExposed(CommandDescriptor command)
    {
        if (!AllowRule.Allows(command) || _options.IsOpenFor?.Invoke(command) is false)
            return false;

        if (!_commands.CanRunInBatch(command))
            _keptOutOfBatches.Value ??= command;

        return true;
    }

    // Runs on the thread of the command handlers before the undo groups of an action of an agent open: the gate of the application first, then the record of the action that
    // the status of an agent shows. A gate that refuses throws, and nothing is recorded.
    private IDisposable? BeginAgentRun(CommandDescriptor descriptor)
    {
        IDisposable? gate = _options.BeginRun?.Invoke(descriptor);

        return BeginActivity(descriptor.Title ?? descriptor.Id, gate);
    }

    // Runs on the thread of the command handlers before the undo step of a batch of an agent opens, as the gate of a run does. The status shows the title of the batch, and
    // the title of each command while it runs. A batch that holds a command that cannot be taken back is refused here, before the gate and before any of its commands runs.
    private IDisposable? BeginAgentBatch(string title)
    {
        if (_keptOutOfBatches.Value is { } command)
        {
            throw new AgentCallRefusedException(
                $"'{command.Title ?? command.Id}' ({command.Id}) cannot be undone, so a batch or a preview cannot hold it. Run it on its own with run_command, and the other commands without it.");
        }

        IDisposable? gate = _options.BeginBatch?.Invoke(title);

        return BeginActivity(title, gate);
    }

    private ActiveRun BeginActivity(string title, IDisposable? gate)
    {
        string? previous = Interlocked.Exchange(ref _activeCommandTitle, title);

        StateChanged?.Invoke(this, EventArgs.Empty);

        return new ActiveRun(this, gate, previous);
    }

    private void EndActivity(string? previous)
    {
        Volatile.Write(ref _activeCommandTitle, previous);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    // The library calls this on the thread of the command handlers, the UI thread, and never twice at once: a request that waited behind an open box is called only when its
    // turn comes, so it is decided here, after the answer "allow all" or with a mode that runs it chosen meanwhile, and shows no box of its own.
    private async Task<CommandMcpApprovalDecision> AskAsync(CommandMcpApprovalRequest request, CancellationToken cancellationToken)
    {
        if (_prompt is not { } prompt)
            return CommandMcpApprovalDecision.Deny;

        // A query only reads: the switch that started the bridge and the rule that lists it are its approval. Allowing it once keeps every call subject to the rule.
        if (request.Command.Kind is CommandKind.Query)
            return CommandMcpApprovalDecision.AllowOnce;

        // The batch is refused before any of its commands runs (BeginAgentBatch), so the user is not asked about it.
        if (request.Batch is not null && _keptOutOfBatches.Value is not null)
            return CommandMcpApprovalDecision.AllowOnce;

        AgentCallEffect? effect = _options.DescribeCall?.Invoke(request.Command, request.Arguments);

        if (DecideWithoutAsking(request.ClientName, request.Command, effect) is { } decided)
            return decided;

        // The user answered for the whole batch when the library asked about an earlier command of it.
        if (request.Batch is { } batch && _batchApprovals.TryGetValue(batch, out BatchApproval? approval))
            return Remember(request, effect, approval.Decision);

        var question = new AgentApprovalRequest(
            request.Command.Id,
            request.Command.Title ?? request.Command.Id,
            request.Command.Description,
            request.ClientName,
            FormatArguments(request.Arguments))
        {
            EffectText = effect?.Text,
            Batch = request.Batch is { } asked ? DescribeBatch(asked, request.ClientName) : null
        };

        AgentApprovalDecision decision = await prompt.AskAsync(question, cancellationToken).ConfigureAwait(false);

        if (decision is AgentApprovalDecision.AllowAllForSession)
        {
            lock (_gate)
            {
                if (_server is not null)
                    _allowAllClients.Add(request.ClientName);
            }
        }

        // A value this version does not know is a refusal, so a prompt can never allow by accident. "Allow all" allows this run once: the library would keep an approval for
        // the session past the end of "allow all", so every later call is decided here again.
        CommandMcpApprovalDecision answer = decision switch
        {
            AgentApprovalDecision.AllowOnce or AgentApprovalDecision.AllowAllForSession => CommandMcpApprovalDecision.AllowOnce,
            AgentApprovalDecision.AllowForSession => CommandMcpApprovalDecision.AllowForSession,
            _ => CommandMcpApprovalDecision.Deny
        };

        // The question showed every command of the batch, so the answer covers them: allow once runs this batch, and allow for the session allows each of its commands.
        if (request.Batch is { } answered && answer is not CommandMcpApprovalDecision.Deny)
            _batchApprovals.AddOrUpdate(answered, new BatchApproval(answer));

        return Remember(request, effect, answer);
    }

    // An approval for the session of a call that the tool describes is kept here, for this effect alone, and the library is told to allow the call once, so it asks here about the next one.
    private CommandMcpApprovalDecision Remember(CommandMcpApprovalRequest request, AgentCallEffect? effect, CommandMcpApprovalDecision decision)
    {
        if (effect is null || decision is not CommandMcpApprovalDecision.AllowForSession)
            return decision;

        lock (_gate)
        {
            // The request names the client by its own claim alone, so with another agent connected the approval could cover the calls of that one too; it then holds for this call only.
            if (_server is not null && Volatile.Read(ref _connectedAgents) <= 1)
                _allowedCalls.Add((request.ClientName, request.Command.Id, effect.Text));
        }

        return CommandMcpApprovalDecision.AllowOnce;
    }

    // The commands of a batch as the question shows them: the title of each from the catalog, a short part of its arguments, what it would do now, and whether it is one that the user is asked about.
    private AgentApprovalBatch DescribeBatch(CommandBatchRequest batch, string clientName)
        => new(batch.Title, batch.Preview, [.. batch.Runs.Select((run, index) => DescribeBatchCommand(run, index + 1, clientName))]);

    private AgentApprovalBatchCommand DescribeBatchCommand(CommandRunRequest run, int position, string clientName)
    {
        string? arguments = FormatArguments(run.Arguments, MaxBatchArgumentsTextLength);

        if (!_commands.Catalog.TryGetDescriptor(run.CommandId, out CommandDescriptor? descriptor))
            return new AgentApprovalBatchCommand(position, run.CommandId, run.CommandId, arguments, NeedsApproval: true);

        AgentCallEffect? effect = descriptor.Kind is CommandKind.Query ? null : _options.DescribeCall?.Invoke(descriptor, run.Arguments);
        bool needsApproval = descriptor.Kind is not CommandKind.Query && DecideWithoutAsking(clientName, descriptor, effect) is null;

        return new AgentApprovalBatchCommand(position, run.CommandId, descriptor.Title ?? run.CommandId, arguments, needsApproval, effect?.Text);
    }

    // The answer that needs no question: "allow all" for the client, a call that the user allowed for the session, or the mode of the tool; null when the user is asked. All of them allow once,
    // not for the session, so the next call asks again once the approval has ended (an agent connected or left), the call does something else or the user chose a mode that asks.
    private CommandMcpApprovalDecision? DecideWithoutAsking(string clientName, CommandDescriptor command, AgentCallEffect? effect)
    {
        lock (_gate)
        {
            if (_allowAllClients.Contains(clientName) || (effect is not null && _allowedCalls.Contains((clientName, command.Id, effect.Text))))
                return CommandMcpApprovalDecision.AllowOnce;
        }

        if (_options.RunsWithoutAsking?.Invoke(command) is not true)
            return null;

        return effect is { AsksInAuto: true } && _options.IsFullControl?.Invoke() is not true ? null : CommandMcpApprovalDecision.AllowOnce;
    }

    // Called under the gate.
    private void ForgetApprovals()
    {
        _allowAllClients.Clear();
        _allowedCalls.Clear();
    }

    private void HandleAgentCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        LogAgentRan(_logger, e.Request.ToString(), e.Result.Outcome);
        AgentCommandRunCompleted?.Invoke(this, e);
    }

    // "Allow all" and the approvals of described calls hold for the agents that were there when the user chose them: an agent that comes or goes ends them, so a new client is asked as before.
    private void HandleAgentConnected(object? sender, AgentConnectedEventArgs e)
    {
        lock (_gate)
        {
            ForgetApprovals();
            Interlocked.Increment(ref _connectedAgents);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void HandleAgentDisconnected(object? sender, AgentDisconnectedEventArgs e)
    {
        lock (_gate)
            ForgetApprovals();

        Interlocked.Decrement(ref _connectedAgents);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void HandleAcceptLoopStopped(object? sender, AcceptLoopStoppedEventArgs e)
    {
        LogFaulted(_logger, e.Exception);
        Faulted?.Invoke(this, new ErrorEventArgs(e.Exception));

        // The server object still looks running but admits no agent. Stopping from inside its own accept loop would wait for itself.
        _ = Task.Run(StopAfterFaultAsync);
    }

    private async Task StopAfterFaultAsync()
    {
        try
        {
            await StopAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            LogStopFailed(_logger, exception);
        }
    }

    // Ends the record of an action or a batch of an agent and closes the gate of the application, whatever way it ended. A run inside a batch gives the status back to the batch.
    private sealed class ActiveRun(AgentBridgeHost owner, IDisposable? gate, string? previousTitle) : IDisposable
    {
        private int _isDisposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
                return;

            owner.EndActivity(previousTitle);
            gate?.Dispose();
        }
    }

    private sealed record BatchApproval(CommandMcpApprovalDecision Decision);
}
