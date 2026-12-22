using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.OperationTracking;

namespace TombLib.Workbench.Commands;

/// <summary>
/// The one place where the commands of the workbench live: the catalog that slices and modules register into, the runner that
/// every surface (key, menu, toolbar, palette, agent) goes through, the tracker of the operations the runs start, and the undo
/// groups that make one run one undo step.
/// </summary>
/// <remarks>
/// <para>
/// The host holds no feature code. A surface asks <see cref="CanRun"/> and calls <see cref="Start"/>, and a feature reads the
/// outcome of every run from <see cref="CommandRunCompleted"/>, which is the single history of the workbench. A failed run is logged here once.
/// </para>
/// <para>
/// A run opens the undo groups of every source added with <see cref="AddUndoGroupSource"/>, in the order they were added, and
/// closes them in reverse order, so a command that edits a document and the explorer is one step in each history.
/// </para>
/// <para>
/// A batch (<see cref="CommandRunner.RunBatchAsync(CommandBatchRequest, CancellationToken)"/>) opens the steps of every source added with
/// <see cref="AddBatchUndoSource"/> in the same way, and the runs of the batch join them, so the batch is one step that the runner keeps or takes back.
/// </para>
/// </remarks>
public sealed partial class CommandHost : ICommandStateNotifier, IDisposable
{
    private readonly ILogger _logger;
    private readonly CommandHostOptions _options;
    private readonly object _undoGate = new();
    private readonly List<Func<CommandDescriptor, IDisposable?>> _undoSources = [];
    private readonly List<Func<string, ICommandUndoHandle?>> _batchSources = [];

    // Set in the flow of a batch that this host opened, so the gate of a run can tell the runner that the command keeps no undo step.
    private readonly AsyncLocal<bool> _isInBatch = new();

    private Func<CommandDescriptor, IDisposable?>[] _undoSnapshot = [];
    private Func<string, ICommandUndoHandle?>[] _batchSnapshot = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandHost"/> class.
    /// </summary>
    /// <param name="options">The dispatcher and the fault callback, or <see langword="null"/> for none.</param>
    /// <param name="logger">The logger that receives the failed runs, or <see langword="null"/> to log nowhere.</param>
    public CommandHost(CommandHostOptions? options = null, ILogger<CommandHost>? logger = null)
    {
        options ??= new CommandHostOptions();
        _options = options;
        _logger = logger ?? NullLogger<CommandHost>.Instance;

        Catalog = new MutableCommandCatalog(options.ReportFault);
        OperationTracker = new OperationTracker(options.Dispatcher, options.ReportFault);

        Runner = CreateRunner();

        Runner.CommandRunCompleted += HandleCommandRunCompleted;
    }

    /// <summary>Gets the catalog that every command is registered into and that surfaces follow.</summary>
    public MutableCommandCatalog Catalog { get; }

    /// <summary>Gets the runner that runs the commands for every surface.</summary>
    public CommandRunner Runner { get; }

    /// <summary>Gets the tracker that lists each run as an operation, which a progress bar or a taskbar button shows.</summary>
    public OperationTracker OperationTracker { get; }

    /// <summary>
    /// Gets a value indicating whether the host runs handlers on a UI dispatcher. Without one a handler runs on the thread that starts
    /// the command, so a caller on a pool thread (the agent bridge) reaches the UI from that thread.
    /// </summary>
    public bool HasDispatcher => _options.Dispatcher is not null;

    /// <summary>Raised once for every run, whatever the outcome, with the request and the result.</summary>
    public event EventHandler<CommandRunCompletedEventArgs>? CommandRunCompleted
    {
        add => Runner.CommandRunCompleted += value;
        remove => Runner.CommandRunCompleted -= value;
    }

    /// <summary>
    /// Registers the commands of a contributor.
    /// </summary>
    /// <param name="contributor">The id of the slice that owns the commands.</param>
    /// <param name="commands">The commands to add.</param>
    /// <returns>The handle that removes exactly this batch when it is disposed.</returns>
    /// <exception cref="ArgumentException">A command id is already in the catalog.</exception>
    public IDisposable Register(string contributor, IEnumerable<CommandDescriptor> commands)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contributor);

        return Catalog.Register(PlaceInMenus(WithIcons(WithAccessKeys(commands))), contributor);
    }

    /// <summary>
    /// Creates another runner over the same catalog, with the dispatcher, the undo groups and the operation tracker of the host.
    /// </summary>
    /// <param name="beginRun">
    /// Opens the gate of a run of an action or an interactive command before the undo groups of the host open, or <see langword="null"/> for none. The runner disposes the
    /// gate after the groups, whatever the outcome. A gate that throws ends the run as failed, so it can refuse a run, and one that sets an ambient value (who started the run)
    /// is seen by the undo group sources and by the handler.
    /// </param>
    /// <param name="beginBatch">
    /// Opens the gate of a batch before the batch steps of the host open, or <see langword="null"/> for none. It receives the title of the batch, and the runner disposes it after
    /// the steps, when the batch is kept or taken back. A gate that throws ends the batch as failed before any run, and an ambient value that it sets is seen by the batch sources
    /// and by every run of the batch.
    /// </param>
    /// <returns>The runner, which raises its own <c>CommandRunCompleted</c> for the runs it starts.</returns>
    /// <remarks>
    /// <para>
    /// A surface that wants a trail of its own, such as the agent bridge, runs through a runner of its own, so its runs are not mixed
    /// with the keys and the menus. The host does not log the failed runs of such a runner; its owner does.
    /// </para>
    /// <para>
    /// The runner runs batches when a batch source was added before it was created (<see cref="AddBatchUndoSource"/>), so a tool whose history cannot take a batch back
    /// offers none. The runner of the host (<see cref="Runner"/>) is created before any source and runs no batch: the keys and the menus run one command at a time.
    /// </para>
    /// </remarks>
    public CommandRunner CreateRunner(Func<CommandDescriptor, IDisposable?>? beginRun = null, Func<string, IDisposable?>? beginBatch = null)
        => new(
            Catalog,
            new CommandRunnerOptions
            {
                Dispatcher = _options.Dispatcher,
                BeginUndoGroup = beginRun is null ? OpenUndoGroups : descriptor => OpenGatedGroups(beginRun, descriptor),
                BeginBatchUndo = _batchSnapshot.Length == 0 ? null : title => OpenBatch(beginBatch, title),
                OperationTracker = OperationTracker,
                ReportFault = _options.ReportFault
            });

    /// <summary>
    /// Registers the commands of a contributor.
    /// </summary>
    /// <param name="contributor">The contributor that supplies the commands.</param>
    /// <returns>The handle that removes exactly this batch when it is disposed.</returns>
    public IDisposable Register(ICommandContributor contributor)
        => Register(contributor.Contributor, contributor.CreateCommands(this));

    /// <summary>
    /// Adds a source of undo groups, so every run of an action or an interactive command opens a group in it.
    /// </summary>
    /// <param name="source">
    /// Opens the group for a descriptor and returns it, or returns <see langword="null"/> to leave the command out of that history.
    /// The runner disposes the group when the run ends, whatever the outcome.
    /// </param>
    /// <returns>The handle that removes the source when it is disposed.</returns>
    public IDisposable AddUndoGroupSource(Func<CommandDescriptor, IDisposable?> source)
    {
        lock (_undoGate)
        {
            _undoSources.Add(source);
            _undoSnapshot = [.. _undoSources];
        }

        return new UndoSourceHandle(this, source);
    }

    /// <summary>
    /// Adds a source of batch steps, so every batch of a runner that the host creates afterwards opens a step in it (<see cref="CreateRunner"/>).
    /// </summary>
    /// <param name="source">
    /// Opens the step of a batch, named by the title it receives, and returns it; or returns <see langword="null"/> when its history cannot hold the batch now, which refuses the batch.
    /// The runs of the batch open their undo groups through the sources of <see cref="AddUndoGroupSource"/>, which must join the open step, so the batch is one step in that history.
    /// </param>
    /// <returns>The handle that removes the source when it is disposed.</returns>
    public IDisposable AddBatchUndoSource(Func<string, ICommandUndoHandle?> source)
    {
        lock (_undoGate)
        {
            _batchSources.Add(source);
            _batchSnapshot = [.. _batchSources];
        }

        return new BatchSourceHandle(this, source);
    }

    /// <summary>Tells whether a command can start now with no arguments, the question a key, a menu item and the palette ask.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> when the catalog holds the command and its availability check names no reason.</returns>
    public bool CanRun(string commandId)
        => Runner.CanRun(commandId);

    /// <summary>
    /// Tells whether a batch can hold a command: it only reads, or its undo step takes back what it changed (<see cref="CommandHostOptions.CannotBeUndone"/>).
    /// </summary>
    /// <param name="descriptor">The command.</param>
    /// <returns><see langword="false"/> when a batch that is taken back would leave the effect of the command behind.</returns>
    /// <remarks>
    /// A batch that reaches such a command stops there and takes back the commands before it. A surface that knows the commands of a batch in advance asks here, so nothing runs at all.
    /// </remarks>
    public bool CanRunInBatch(CommandDescriptor descriptor)
        => descriptor.Kind is CommandKind.Query || _options.CannotBeUndone?.Invoke(descriptor.Id) is not true;

    /// <summary>Starts a command with no arguments and returns, as a key press or a menu click does.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <remarks><see cref="CommandRunCompleted"/> reports how the run ended.</remarks>
    public void Start(string commandId)
        => Runner.Start(new CommandRunRequest(commandId));

    /// <summary>Runs a command and waits for the answer.</summary>
    /// <param name="request">The command id and its arguments.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The result of the run, which says how it ended instead of throwing.</returns>
    public Task<CommandRunResult> RunAsync(CommandRunRequest request, CancellationToken cancellationToken = default)
        => Runner.RunAsync(request, cancellationToken);

    /// <summary>
    /// Tells the surfaces that the state of a command changed, such as its availability, check mark or title.
    /// </summary>
    /// <param name="commandId">The command that changed, or <see langword="null"/> when any may have changed.</param>
    public void RaiseCommandStateChanged(string? commandId = null)
        => Runner.RaiseCommandStateChanged(commandId);

    /// <inheritdoc />
    public void Dispose()
        => Runner.CommandRunCompleted -= HandleCommandRunCompleted;

    private static void CloseInReverse(List<IDisposable> groups)
    {
        List<Exception>? failures = null;

        for (int i = groups.Count - 1; i >= 0; i--)
        {
            try
            {
                groups[i].Dispose();
            }
            catch (Exception exception)
            {
                (failures ??= []).Add(exception);
            }
        }

        if (failures is not null)
            throw failures.Count == 1 ? failures[0] : new AggregateException(failures);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The command {Request} failed.")]
    private static partial void LogCommandFailed(ILogger logger, Exception? exception, string request);

    // A command takes the menu and the group of its row of the table; a command that the table does not name has no menu, and one that declares a menu of its own is refused.
    private CommandDescriptor[] PlaceInMenus(CommandDescriptor[] commands)
        => _options.MenuLayout is { } layout ? [.. commands.Select(layout.Place)] : commands;

    // A command that declares no access key gets the one that the table of the host gives its id.
    private CommandDescriptor[] WithAccessKeys(IEnumerable<CommandDescriptor> commands)
    {
        Func<string, char?>? getAccessKey = _options.GetAccessKey;

        return [.. commands.Select(command => getAccessKey is not null && command.AccessKey is null && getAccessKey(command.Id) is { } key ? command.WithAccessKey(key) : command)];
    }

    // A command that declares no icon gets the one that the table of the host gives its id.
    private CommandDescriptor[] WithIcons(CommandDescriptor[] commands)
    {
        Func<string, string?>? getIcon = _options.GetIcon;

        return getIcon is null ? commands : [.. commands.Select(command => command.IconKey is null && getIcon(command.Id) is { } icon ? command.WithIcon(icon) : command)];
    }

    // The gate opens first and closes last, so the undo groups see what the gate set up and the gate outlives them. In a batch, a command for which no source opens a group
    // keeps no undo step, such as an undo: the gate closes and the runner sees no group, so it refuses the run instead of letting a change escape the step of the batch.
    private IDisposable? OpenGatedGroups(Func<CommandDescriptor, IDisposable?> beginRun, CommandDescriptor descriptor)
    {
        IDisposable? gate = beginRun(descriptor);
        IDisposable? groups;

        try
        {
            groups = OpenUndoGroups(descriptor);
        }
        catch
        {
            gate?.Dispose();
            throw;
        }

        if (gate is null)
            return groups;

        if (groups is not null)
            return new UndoGroupSet([gate, groups]);

        if (!_isInBatch.Value)
            return gate;

        gate.Dispose();

        return null;
    }

    private IDisposable? OpenUndoGroups(CommandDescriptor descriptor)
    {
        // The groups would hold nothing of what the command does, so the batch is told that it keeps no undo step.
        if (_isInBatch.Value && !CanRunInBatch(descriptor))
            return null;

        Func<CommandDescriptor, IDisposable?>[] sources = _undoSnapshot;

        if (sources.Length == 0)
            return null;

        var groups = new List<IDisposable>(sources.Length);

        try
        {
            foreach (Func<CommandDescriptor, IDisposable?> source in sources)
            {
                if (source(descriptor) is { } group)
                    groups.Add(group);
            }
        }
        catch
        {
            CloseInReverse(groups);
            throw;
        }

        return groups.Count == 0 ? null : new UndoGroupSet(groups);
    }

    private void HandleCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        if (e.Result.Outcome is CommandRunOutcome.Failed)
            LogCommandFailed(_logger, e.Result.Exception, e.Request.ToString());
    }

    private void RemoveUndoSource(Func<CommandDescriptor, IDisposable?> source)
    {
        lock (_undoGate)
        {
            if (_undoSources.Remove(source))
                _undoSnapshot = [.. _undoSources];
        }
    }

    private void RemoveBatchSource(Func<string, ICommandUndoHandle?> source)
    {
        lock (_undoGate)
        {
            if (_batchSources.Remove(source))
                _batchSnapshot = [.. _batchSources];
        }
    }

    private sealed class BatchSourceHandle(CommandHost host, Func<string, ICommandUndoHandle?> source) : IDisposable
    {
        public void Dispose()
            => host.RemoveBatchSource(source);
    }

    private sealed class UndoSourceHandle(CommandHost host, Func<CommandDescriptor, IDisposable?> source) : IDisposable
    {
        public void Dispose()
            => host.RemoveUndoSource(source);
    }

    // One run opens one group per source, and the run closes them as one, last opened first.
    private sealed class UndoGroupSet(List<IDisposable> groups) : IDisposable
    {
        public void Dispose()
            => CloseInReverse(groups);
    }
}
