using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Commands.Mcp;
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
/// cannot reach it; the architecture tests keep the networking assemblies out of the workbench.</description></item>
/// <item><description>The reach is the <see cref="AgentAllowRule"/>, an explicit list of command ids with no default, which the host
/// reads on every call, so a change of the list applies at once. A command that is not listed is neither shown nor runnable, and the
/// commands that control the bridge can never be listed. Interactive commands and presets are refused by the library.</description></item>
/// <item><description>The user is asked before the first run of each listed action in a session (<see cref="IAgentApprovalPrompt"/>).
/// The bridge does not start without a prompt. A missing answer, an exception and a refusal all end the call as refused. A query only reads, so it never asks: the
/// switch that started the bridge and the rule are its approval. Auto mode (<see cref="AgentBridgeOptions.IsAutoMode"/>), which the user turns on for a tool, runs the
/// listed actions without a question too, and the answer "allow all" of the prompt does the same until an agent connects or leaves. Commands run on the UI thread, so the
/// command host needs a dispatcher: the bridge does not start without one either.</description></item>
/// <item><description>The agent runs through a runner of its own, so <see cref="AgentCommandRunCompleted"/> is the trail of what the agent did, apart from
/// the keys and the menus. Each run is logged.</description></item>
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

    private readonly CommandHost _commands;
    private readonly AgentBridgeOptions _options;
    private readonly IAgentApprovalPrompt? _prompt;
    private readonly ILogger _logger;
    private readonly object _gate = new();

    private readonly HashSet<string> _allowAllClients = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _oneQuestionAtATime = new(1, 1);

    private AgentAllowRule _allowRule;
    private CommandMcpServer? _server;
    private CommandRunner? _runner;
    private Task _stopTask = Task.CompletedTask;
    private int _connectedAgents;
    private string? _activeCommandTitle;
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
    /// counted, because it changes nothing and ends at once.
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
                _stopTask = StopCoreAsync(server, _runner);
                _server = null;
                _runner = null;
            }

            return _stopTask;
        }
    }

    /// <summary>
    /// Writes the setup text of every common agent for the running bridge: a command line or a configuration entry each, naming this
    /// executable and the relay argument.
    /// </summary>
    /// <returns>The snippets, or an empty list while the bridge is off, because the text names the bridge that serves.</returns>
    public IReadOnlyList<CommandMcpAgentSnippet> GetSnippets()
    {
        CommandMcpServer? server;

        lock (_gate)
            server = _server;

        if (server is null)
            return [];

        return CommandMcpAgentSnippetFactory.Create(server, new CommandMcpAgentSnippetOptions { RelayArguments = [.. _options.RelayArguments] });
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

    [LoggerMessage(Level = LogLevel.Error, Message = "The agent bridge stopped serving after an unexpected error.")]
    private static partial void LogFaulted(ILogger logger, Exception exception);

    private static string? FormatArguments(JsonElement? arguments)
    {
        if (arguments is not { ValueKind: not (JsonValueKind.Undefined or JsonValueKind.Null) } value)
            return null;

        string text = value.GetRawText();

        return text.Length > MaxArgumentsTextLength ? text[..MaxArgumentsTextLength] + "..." : text;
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

            CommandRunner runner = _commands.CreateRunner(BeginAgentRun);
            _allowAllClients.Clear();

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
            _allowAllClients.Clear();

        Volatile.Write(ref _connectedAgents, 0);
        Volatile.Write(ref _activeCommandTitle, null);
        LogStopped(_logger);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    // Runs on a bridge thread, once for each listed command and each call, so it reads no UI state.
    private bool IsExposed(CommandDescriptor command)
        => AllowRule.Allows(command) && (_options.IsOpenFor?.Invoke(command) ?? true);

    // Runs on the thread of the command handlers before the undo groups of an action of an agent open: the gate of the application first, then the record of the action that
    // the status of an agent shows. A gate that refuses throws, and nothing is recorded.
    private IDisposable? BeginAgentRun(CommandDescriptor descriptor)
    {
        IDisposable? gate = _options.BeginRun?.Invoke(descriptor);

        Volatile.Write(ref _activeCommandTitle, descriptor.Title ?? descriptor.Id);
        StateChanged?.Invoke(this, EventArgs.Empty);

        return new ActiveRun(this, gate);
    }

    private void EndAgentRun()
    {
        Volatile.Write(ref _activeCommandTitle, null);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task<CommandMcpApprovalDecision> AskAsync(CommandMcpApprovalRequest request, CancellationToken cancellationToken)
    {
        if (_prompt is not { } prompt)
            return CommandMcpApprovalDecision.Deny;

        // A query only reads: the switch that started the bridge and the rule that lists it are its approval. Allowing it once keeps every call subject to the rule.
        if (request.Command.Kind is CommandKind.Query)
            return CommandMcpApprovalDecision.AllowOnce;

        if (DecideWithoutAsking(request.ClientName) is { } decided)
            return decided;

        // One question at a time, so a request that waited behind an open box is decided again when its turn comes: after the answer "allow all", or with auto mode turned
        // on meanwhile, it shows no box of its own.
        try
        {
            await _oneQuestionAtATime.WaitAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return CommandMcpApprovalDecision.Deny;
        }

        try
        {
            return await AskInTurnAsync(prompt, request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _oneQuestionAtATime.Release();
        }
    }

    // The answer that needs no question: "allow all" for the client, or auto mode of the tool; null when the user is asked.
    private CommandMcpApprovalDecision? DecideWithoutAsking(string clientName)
    {
        lock (_gate)
        {
            if (_allowAllClients.Contains(clientName))
                return CommandMcpApprovalDecision.AllowForSession;
        }

        // Once, and not for the session, so auto mode that the user turns off asks again at the next call.
        return _options.IsAutoMode?.Invoke() is true ? CommandMcpApprovalDecision.AllowOnce : null;
    }

    // Runs on the thread of the command handlers, the UI thread, with the turn of the question.
    private async Task<CommandMcpApprovalDecision> AskInTurnAsync(IAgentApprovalPrompt prompt, CommandMcpApprovalRequest request, CancellationToken cancellationToken)
    {
        if (DecideWithoutAsking(request.ClientName) is { } decided)
            return decided;

        var question = new AgentApprovalRequest(
            request.Command.Id,
            request.Command.Title ?? request.Command.Id,
            request.Command.Description,
            request.ClientName,
            FormatArguments(request.Arguments));

        AgentApprovalDecision decision = await prompt.AskAsync(question, cancellationToken).ConfigureAwait(false);

        if (decision is AgentApprovalDecision.AllowAllForSession)
        {
            lock (_gate)
            {
                if (_server is not null)
                    _allowAllClients.Add(request.ClientName);
            }
        }

        // A value this version does not know is a refusal, so a prompt can never allow by accident.
        return decision switch
        {
            AgentApprovalDecision.AllowOnce => CommandMcpApprovalDecision.AllowOnce,
            AgentApprovalDecision.AllowForSession or AgentApprovalDecision.AllowAllForSession => CommandMcpApprovalDecision.AllowForSession,
            _ => CommandMcpApprovalDecision.Deny
        };
    }

    private void HandleAgentCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        LogAgentRan(_logger, e.Request.ToString(), e.Result.Outcome);
        AgentCommandRunCompleted?.Invoke(this, e);
    }

    // "Allow all" holds for the agents that were there when the user chose it: an agent that comes or goes ends it, so a new client is asked as before.
    private void HandleAgentConnected(object? sender, AgentConnectedEventArgs e)
    {
        lock (_gate)
            _allowAllClients.Clear();

        Interlocked.Increment(ref _connectedAgents);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void HandleAgentDisconnected(object? sender, AgentDisconnectedEventArgs e)
    {
        lock (_gate)
            _allowAllClients.Clear();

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

    // Ends the record of an action of an agent and closes the gate of the application, whatever way the run ended.
    private sealed class ActiveRun(AgentBridgeHost owner, IDisposable? gate) : IDisposable
    {
        private int _isDisposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
                return;

            owner.EndAgentRun();
            gate?.Dispose();
        }
    }
}
