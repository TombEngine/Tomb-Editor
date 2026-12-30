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
using TombEditor.ExtensionHosting;
using TombEditor.Sessions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// Gives <c>edit.undo</c> and <c>edit.redo</c> of the Toolkit to the command host, over the history of the open level (<see cref="LegacyUndoBridge"/>), and makes every run of a command of the editor one undo step.
/// </summary>
/// <remarks>
/// <para>
/// <b>One step for each run.</b> The host calls <see cref="CreateCommands"/> with itself, which is where the group source is added: a run of any command except undo and redo opens a run of the
/// bridge (<see cref="LegacyUndoBridge.BeginRun"/>), so all the pushes that the command makes, a dialog that it opens included, are one step named by the title of the command. The two undo
/// commands open none, and neither do the commands of the extensions: one of them can go on for long while the user works and undoes, so its edits find their step themselves
/// (<see cref="LegacyUndoBridge.RunWhole"/>). The step of a command that an extension runs belongs to the extension, and joins those of the command or the group of edits that it is run in.
/// </para>
/// <para>
/// <b>Ids.</b> The commands are <c>edit.undo</c> and <c>edit.redo</c>, the ids of the Toolkit. The interactive commands <c>Undo</c> and <c>Redo</c> keep their ids, because the keys, the keyboard dialog, the
/// menu, the toolbar and the characterization tests all use those names; the contributor claims them as a command group does (<see cref="ICommandGroup"/>) and declares them with the descriptor of
/// every entry of the table (<see cref="InteractiveCommandDescriptors"/>). They play the same history (the legacy manager is a front of
/// <see cref="LegacyUndoBridge"/>), so a key bound to <c>Undo</c> and a menu item bound to <c>edit.undo</c> do the same. The interactive ids open no run, and the Toolkit ids cannot be a former id of them (the
/// catalog refuses a former id that is the id of another command). Moving the key bindings to the new ids is a change of the key files and of the menus.
/// </para>
/// <para>
/// <b>Refusals are shown.</b> A step that is blocked (an undo block of the editor) or that the level no longer fits does not run; the history answers it as data of a completed run, so the
/// bridge shows the reason to the user as a warning, as the legacy manager did, and the run still ends as completed.
/// </para>
/// <para>
/// No level is open when the host builds its catalog, and every level has a history of its own, so every use of the history reads the history of the level that is open when it is asked, and the surfaces are told of a change of a history from its first use on.
/// </para>
/// </remarks>
public sealed class TombEditorUndoContributor : ICommandContributor, ICommandGroup, IDisposable
{
    /// <summary>The id of the undo command, which is the id that the Toolkit gives (<see cref="UndoCommandSet.UndoCommandId"/>).</summary>
    public const string UndoId = "edit.undo";

    /// <summary>The id of the redo command, which is the id that the Toolkit gives (<see cref="UndoCommandSet.RedoCommandId"/>).</summary>
    public const string RedoId = "edit.redo";

    private const string InteractiveUndoId = "Undo";
    private const string InteractiveRedoId = "Redo";

    private static readonly string[] s_notifiedIds = [UndoId, RedoId];

    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<EditorUndoManager> _history;
    private readonly InteractiveCommandRunner _runner;
    private readonly InteractiveCommandStates _states;
    private readonly LegacyUndoTexts _texts;
    private readonly ExtensionRuns? _runs;

    private CommandHost? _host;
    private LegacyUndoBridge? _listening;

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEditorUndoContributor"/> class.
    /// </summary>
    /// <param name="sessions">Tells whether a level is open.</param>
    /// <param name="history">Gives the history of the level that is open, which the commands act on.</param>
    /// <param name="runner">Runs the interactive commands.</param>
    /// <param name="states">Tells which interactive commands are toggles and whether they are on, for the descriptors of <c>Undo</c> and <c>Redo</c>.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the English words.</param>
    /// <param name="texts">
    /// The words of the histories of the program, which take the language of the user here, so a history speaks it from its first step; or <see langword="null"/> for words of
    /// the commands alone.
    /// </param>
    /// <param name="runs">Knows which extension runs a command, whose step it is then, or <see langword="null"/> when none does.</param>
    public TombEditorUndoContributor(
        ILevelSessionHost sessions,
        ICurrent<EditorUndoManager> history,
        InteractiveCommandRunner runner,
        InteractiveCommandStates states,
        ILocalizationService? text = null,
        LegacyUndoTexts? texts = null,
        ExtensionRuns? runs = null)
    {
        _sessions = sessions;
        _history = history;
        _runner = runner;
        _states = states;
        _runs = runs;
        _texts = texts ?? new();

        // A key that the language file lacks gives no words, so the English words of the bridge stand in (the indexer of the service answers the last segment of the key).
        if (text is not null)
            _texts.Lookup = key => text.TryGet("~TombEditor.Undo." + key, out string? value) ? value : null;
    }

    /// <summary>
    /// Stops listening to the history of the open level, which outlives the host when the container is disposed first (a test builds one host for each case).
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
    /// Tells whether a command id is one of the undo commands, under the id of the Toolkit or under the name of the interactive command; neither opens a run.
    /// </summary>
    /// <param name="commandId">The id.</param>
    /// <returns><see langword="true"/> for undo and redo.</returns>
    public static bool IsUndoOrRedo(string commandId)
        => commandId is UndoId or RedoId or InteractiveUndoId or InteractiveRedoId;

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
        }

        return
        [
            CreateCommand(isUndo: true),
            CreateCommand(isUndo: false),
            .. InteractiveCommandIds.Select(id => InteractiveCommandDescriptors.Create(CommandHandler.GetCommand(id), _states, _runner.Run))
        ];
    }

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

    // The group of a run is a run of the bridge, which collects the pushes of the thread until the run ends: a push from a dialog that the command opened is in the run, whatever async context
    // the nested message loop of the dialog carries.
    private IDisposable? BeginRun(CommandDescriptor descriptor)
    {
        if (IsUndoOrRedo(descriptor.Id) || ExtensionCommands.IsExtensionCommand(descriptor.Id) || GetBridge() is not { } bridge)
            return null;

        string title = string.IsNullOrWhiteSpace(descriptor.Title) ? descriptor.Id : descriptor.Title;

        return bridge.BeginRun(title, FindWork());
    }

    // A command that an extension runs is a part of the command or the group that it is run in, as the edits there are. A stroke of a tool has a step that can be given up as a whole, which no command can.
    private UndoWork? FindWork()
    {
        if (_runs?.CommandCaller is not { } extension)
            return null;

        ExtensionRun? run = _runs.Current;
        string author = run?.ExtensionId ?? extension;

        return run is { Owner: not RunningStroke } && _sessions.Current is { } session && run.CanChange(session)
            ? new UndoWork(author) { Owner = run, Title = run.Title }
            : new UndoWork(author);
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

    // The history is read when it is asked for, never when the commands are created. The first time that the bridge of a level is seen, the host starts to hear of its changes (and stops
    // hearing the history of the level before), and the bridge takes the words of the user's language.
    private LegacyUndoBridge? GetBridge()
    {
        if (_sessions.Current is null)
            return null;

        LegacyUndoBridge bridge = _history.Value.Bridge;

        if (!ReferenceEquals(bridge, _listening))
        {
            if (_listening is not null)
                _listening.StackChanged -= HandleStackChanged;

            bridge.StackChanged += HandleStackChanged;
            bridge.Texts.Lookup = _texts.Lookup;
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
