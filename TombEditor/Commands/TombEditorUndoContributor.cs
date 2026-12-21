#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Agent;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// Gives <c>edit.undo</c> and <c>edit.redo</c> of the Toolkit to the command host, over the history of the editor (<see cref="LegacyUndoBridge"/>), and makes every command run one undo step.
/// </summary>
/// <remarks>
/// <para>
/// <b>One step for each run.</b> The host calls <see cref="CreateCommands"/> with itself, which is where the group source is added: a run of any command except undo and redo opens a run of the
/// bridge (<see cref="LegacyUndoBridge.BeginRun"/>), so all the pushes that the command makes, a dialog that it opens included, are one step named by the title of the command. The runner of the
/// menus, buttons and keys and the runner of the agent bridge both open their groups through the host. The two undo commands open none.
/// </para>
/// <para>
/// <b>Batches.</b> A batch of the agent bridge (the <c>run_batch</c> tool) opens one step of the bridge for all its runs (<see cref="LegacyUndoBridge.BeginBatch"/>), which the host takes as
/// a batch source: the run of each command of the batch collects into it, so the batch is one step, named by the title of the batch with the word Agent in front, which the runner keeps or
/// takes back whole. Undo, redo and <c>edit.undo-own</c> open no run, so a batch that holds one of them ends before it runs.
/// </para>
/// <para>
/// <b>Ids.</b> The commands are <c>edit.undo</c> and <c>edit.redo</c>, the ids of the Toolkit. The interactive commands <c>Undo</c> and <c>Redo</c> keep their ids, because the keys, the keyboard dialog, the
/// menu, the toolbar and the characterization tests all use those names; the contributor claims them as a command group does (<see cref="ICommandGroup"/>) and declares them with the descriptor of
/// every entry of the table (<see cref="InteractiveCommandDescriptors"/>). They play the same history (the legacy manager is a front of
/// <see cref="LegacyUndoBridge"/>), so a key bound to <c>Undo</c> and a menu item bound to <c>edit.undo</c> do the same. The interactive ids open no run, and the Toolkit ids cannot be a former id of them (the
/// catalog refuses a former id that is the id of another command). Moving the key bindings to the new ids is a change of the key files and of the menus.
/// </para>
/// <para>
/// <b>Authors.</b> The step of a run records who ran the command (<see cref="AgentRunOrigin"/>): the user, or an agent, whose step is named with the word Agent in front of the title.
/// <c>edit.undo-own</c> takes back the newest steps of an agent and stops at the first step of the user, so an agent can undo its own work and never the user's; <c>edit.undo</c> and
/// <c>edit.redo</c> play any step. The run activity of the user (<see cref="UserRunActivity"/>) is a source of groups of the host beside the steps, so the agent bridge knows while the user runs a command.
/// </para>
/// <para>
/// <b>Refusals are shown.</b> A step that is blocked (an undo block of the editor) or that the level no longer fits does not run; the history answers it as data of a completed run, so the
/// bridge shows the reason to the user as a warning, as the legacy manager did, and the run still ends as completed.
/// </para>
/// <para>
/// The editor does not exist when the host builds its catalog, and every level has a history of its own, so every use of the history reads the history of the current level of
/// the editor when it is asked, and the surfaces are told of a change of a history from its first use on.
/// </para>
/// </remarks>
public sealed class TombEditorUndoContributor : ICommandContributor, ICommandGroup, IDisposable
{
    /// <summary>The id of the undo command, which is the id that the Toolkit gives (<see cref="UndoCommandSet.UndoCommandId"/>).</summary>
    public const string UndoId = "edit.undo";

    /// <summary>The id of the redo command, which is the id that the Toolkit gives (<see cref="UndoCommandSet.RedoCommandId"/>).</summary>
    public const string RedoId = "edit.redo";

    /// <summary>The id of the command that undoes the newest steps of an agent and no step of the user.</summary>
    public const string AgentUndoId = "edit.undo-own";

    private const int MaxAgentUndoSteps = 100;

    private const string InteractiveUndoId = "Undo";
    private const string InteractiveRedoId = "Redo";

    private static readonly string[] s_notifiedIds = [UndoId, RedoId];

    private readonly EditorAccessor _editor;
    private readonly InteractiveCommandStates _states;
    private readonly Func<IWindowOwner?> _getWindowOwner;
    private readonly UserRunActivity? _activity;
    private readonly TombEditorAgentSteps? _agentSteps;
    private readonly LegacyUndoTexts _texts;

    private CommandHost? _host;
    private LegacyUndoBridge? _listening;

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEditorUndoContributor"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor whose history the commands act on.</param>
    /// <param name="states">Tells which interactive commands are toggles and whether they are on, for the descriptors of <c>Undo</c> and <c>Redo</c>.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the English words.</param>
    /// <param name="activity">Counts the runs of the user, which the agent bridge reads, or <see langword="null"/> when nothing reads them.</param>
    /// <param name="agentSteps">Keeps the journal of the steps of an agent session, which follows the history from its first use on, or <see langword="null"/> when nothing keeps it.</param>
    /// <param name="texts">
    /// The words of the histories of the program, which take the language of the user here, so a history speaks it from its first step; or <see langword="null"/> for words of
    /// the commands alone.
    /// </param>
    /// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment (see <see cref="InteractiveCommandDescriptors.GetWindowOwnerSource"/>).</param>
    public TombEditorUndoContributor(
        EditorAccessor editor,
        InteractiveCommandStates states,
        ILocalizationService? text = null,
        UserRunActivity? activity = null,
        TombEditorAgentSteps? agentSteps = null,
        LegacyUndoTexts? texts = null,
        Func<IWindowOwner?>? getWindowOwner = null)
    {
        _editor = editor;
        _states = states;
        _getWindowOwner = InteractiveCommandDescriptors.GetWindowOwnerSource(getWindowOwner);
        _activity = activity;
        _agentSteps = agentSteps;
        _texts = texts ?? new();

        // A key that the language file lacks gives no words, so the English words of the bridge stand in (the indexer of the service answers the last segment of the key).
        if (text is not null)
            _texts.Lookup = key => text.TryGet("~TombEditor.Undo." + key, out string? value) ? value : null;
    }

    /// <summary>
    /// Stops listening to the history of the editor, which outlives the host when the container is disposed first (a test builds one host for each case).
    /// </summary>
    public void Dispose()
    {
        if (_listening is not { } bridge)
            return;

        bridge.StackChanged -= HandleStackChanged;

        if (bridge.Texts.Lookup == _texts.Lookup)
            bridge.Texts.Lookup = null;

        _listening = null;
        _host = null;
    }

    /// <inheritdoc />
    public string Contributor => "undo";

    /// <summary>Gets the names of the interactive commands that the contributor claims: <c>Undo</c> and <c>Redo</c>, of the type <see cref="CommandType.General"/>.</summary>
    internal static IReadOnlyList<string> InteractiveCommandIds { get; } = [InteractiveUndoId, InteractiveRedoId];

    /// <inheritdoc />
    public IReadOnlyCollection<string> ClaimedIds
        => InteractiveCommandIds;

    /// <summary>
    /// Tells whether a command id is one of the undo commands, under the id of the Toolkit or under the name of the interactive command, or the undo of an agent; none of them opens a run.
    /// </summary>
    /// <param name="commandId">The id.</param>
    /// <returns><see langword="true"/> for undo and redo.</returns>
    public static bool IsUndoOrRedo(string commandId)
        => commandId is UndoId or RedoId or InteractiveUndoId or InteractiveRedoId or AgentUndoId;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The notifier is not the command host, which owns the runners that the undo groups open on.</exception>
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        if (state is not CommandHost host)
            throw new InvalidOperationException("The undo commands are registered by the command host, which opens the undo groups of the runs.");

        // The sources of the undo groups are added once for a host, so asking for the commands again (a test that lists what each group declares) does not open every run twice.
        if (!ReferenceEquals(_host, host))
        {
            _host = host;
            host.AddUndoGroupSource(BeginRun);
            host.AddBatchUndoSource(BeginBatch);

            if (_activity is not null)
                host.AddUndoGroupSource(_activity.Begin);
        }

        return
        [
            CreateCommand(isUndo: true),
            CreateCommand(isUndo: false),
            CreateAgentUndoCommand(),
            .. InteractiveCommandIds.Select(id => InteractiveCommandDescriptors.Create(CommandHandler.GetCommand(id), _states, RunInteractive))
        ];
    }

    // The arguments of the main menu: the editor, and the window that owns the dialogs of the moment.
    private void RunInteractive(CommandObj command)
        => InteractiveCommandDescriptors.Run(command, _editor, _getWindowOwner);

    private CommandDescriptor CreateCommand(bool isUndo)
    {
        return CommandDescriptor.Create<UndoCommandResult>(
                isUndo ? UndoId : RedoId,
                CommandKind.Action,
                async (_, cancellationToken) => await RunAsync(isUndo, cancellationToken))
            .WithTitle(_texts.Get(isUndo ? "EditUndo" : "EditRedo"))
            .WithCategory(CommandType.General.ToString())
            .WithDescription(_texts.Get(isUndo ? "EditUndoDescription" : "EditRedoDescription"))
            .WithAvailability(() => GetUnavailableReason(isUndo))
            .WithContextTitle(() => GetNextTitle(isUndo));
    }

    private CommandDescriptor CreateAgentUndoCommand()
    {
        return CommandDescriptor.Create<AgentUndoArguments, AgentUndoResult>(
                AgentUndoId,
                CommandKind.Action,
                async (arguments, _, cancellationToken) => await RunAgentUndoAsync(arguments, cancellationToken))
            .WithTitle(_texts.Get("AgentUndo"))
            .WithCategory(CommandType.General.ToString())
            .WithDescription(_texts.Get("AgentUndoDescription"))
            .WithAvailability(() => GetBridge() is null ? _texts.Get("NoEditor") : null);
    }

    // The group of a run is a run of the bridge, which collects the pushes of the thread until the run ends: a push from a dialog that the command opened is in the run, whatever async context
    // the nested message loop of the dialog carries. The step of an agent is named with the word Agent in front, which the Edit menu then shows.
    private IDisposable? BeginRun(CommandDescriptor descriptor)
    {
        if (IsUndoOrRedo(descriptor.Id) || GetBridge() is not { } bridge)
            return null;

        string title = string.IsNullOrWhiteSpace(descriptor.Title) ? descriptor.Id : descriptor.Title;

        return AgentRunOrigin.IsAgentRun
            ? bridge.BeginRun(_texts.Format("AgentStep", title), AgentRunOrigin.AgentAuthor, descriptor.Id)
            : bridge.BeginRun(title, AgentRunOrigin.UserAuthor, descriptor.Id);
    }

    // The step of a batch is named as the step of a run is: by its title, with the word Agent in front when an agent runs it. Without an editor there is no history to hold it.
    private ICommandUndoHandle? BeginBatch(string title)
    {
        if (GetBridge() is not { } bridge)
            return null;

        return AgentRunOrigin.IsAgentRun
            ? bridge.BeginBatch(_texts.Format("AgentStep", title), AgentRunOrigin.AgentAuthor)
            : bridge.BeginBatch(title);
    }

    // Undoes the newest steps of an agent one at a time, each checked for its author as it plays: the first step of the user ends the undo, and is never touched.
    private async Task<AgentUndoResult> RunAgentUndoAsync(AgentUndoArguments arguments, CancellationToken cancellationToken)
    {
        if (arguments.Steps is < 1 or > MaxAgentUndoSteps)
            throw new CommandInvalidArgumentsException($"steps is {arguments.Steps}: pass a number from 1 to {MaxAgentUndoSteps}.");

        LegacyUndoBridge bridge = GetBridge() ?? throw new CommandUnavailableException(_texts.Get("NoEditor"));
        var undone = new List<string>();
        string? stoppedBecause = null;

        while (undone.Count < arguments.Steps)
        {
            if (!bridge.CanUndo)
            {
                stoppedBecause = _texts.Get("NothingToUndo");
                break;
            }

            UndoResult result = await bridge.UndoIfAuthorAsync(AgentRunOrigin.AgentAuthor, cancellationToken);

            if (result.Outcome is UndoOutcome.Applied)
            {
                undone.Add(result.Description ?? string.Empty);
                continue;
            }

            if (result.Outcome is UndoOutcome.Failed && result.Exception is { } exception)
                ExceptionDispatchInfo.Capture(exception).Throw();

            if (result.Outcome is UndoOutcome.Canceled)
                throw new OperationCanceledException(cancellationToken);

            stoppedBecause = result.Outcome is UndoOutcome.NotByAuthor
                ? _texts.Format("AgentUndoNotByAgent", result.Description ?? string.Empty)
                : result.Message ?? _texts.Get("Blocked");

            break;
        }

        // Nothing was undone: the run is refused with the reason, so the agent cannot take an empty answer for success.
        if (undone.Count == 0)
            throw new CommandUnavailableException(stoppedBecause ?? _texts.Get("NothingToUndo"));

        return new AgentUndoResult(
            undone,
            stoppedBecause,
            bridge.CountNewestUndoStepsBy(AgentRunOrigin.AgentAuthor),
            bridge.NextUndoDescription,
            bridge.CanUndo && bridge.NextUndoAuthor == AgentRunOrigin.AgentAuthor);
    }

    private async Task<UndoCommandResult> RunAsync(bool isUndo, CancellationToken cancellationToken)
    {
        LegacyUndoBridge bridge = GetBridge() ?? throw new InvalidOperationException(_texts.Get("NoEditor"));
        UndoResult result = isUndo ? await bridge.UndoAsync(cancellationToken) : await bridge.RedoAsync(cancellationToken);

        switch (result.Outcome)
        {
            case UndoOutcome.Failed when result.Exception is { } exception:
                ExceptionDispatchInfo.Capture(exception).Throw();
                break;

            case UndoOutcome.Canceled:
                throw new OperationCanceledException(cancellationToken);
        }

        return new UndoCommandResult(result.Outcome, result.Description, result.Message)
        {
            Author = result.Author,
            BlockingDescription = result.BlockingDescription,
            BlockingEntryCount = result.BlockingEntryCount
        };
    }

    // A block of the editor is not a reason here: the command runs and the refusal tells the user why nothing happened.
    private string? GetUnavailableReason(bool isUndo)
    {
        if (GetBridge() is not { } bridge)
            return _texts.Get("NoEditor");

        return (isUndo ? bridge.CanUndo : bridge.CanRedo) ? null : _texts.Get(isUndo ? "NothingToUndo" : "NothingToRedo");
    }

    private string? GetNextTitle(bool isUndo)
    {
        string? next = isUndo ? GetBridge()?.NextUndoDescription : GetBridge()?.NextRedoDescription;

        return next is null ? null : _texts.Format(isUndo ? "EditUndoNext" : "EditRedoNext", next);
    }

    // The editor is read when it is asked for, never when the commands are created. The first time that the bridge of a level is seen, the host starts to hear of its changes (and stops
    // hearing the history of the level before), the bridge takes the words of the user's language and the journal of the agent session starts to follow its steps.
    private LegacyUndoBridge? GetBridge()
    {
        if (!_editor.IsAvailable || _editor.Current.UndoManager?.Bridge is not { } bridge)
            return null;

        if (!ReferenceEquals(bridge, _listening))
        {
            if (_listening is not null)
                _listening.StackChanged -= HandleStackChanged;

            bridge.StackChanged += HandleStackChanged;
            bridge.Texts.Lookup = _texts.Lookup;
            _agentSteps?.Attach(bridge);
            _listening = bridge;
        }

        return bridge;
    }

    private void HandleStackChanged(object? sender, EventArgs e)
    {
        if (_host is not { } host)
            return;

        foreach (string id in s_notifiedIds)
            host.RaiseCommandStateChanged(id);
    }
}
