#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Composition;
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
/// <b>Ids.</b> The commands are <c>edit.undo</c> and <c>edit.redo</c>, the ids of the Toolkit. The legacy commands <c>Undo</c> and <c>Redo</c> stay registered by <see cref="LegacyCommandContributor"/>, because the keys,
/// the keyboard dialog, the menu, the toolbar and the characterization tests all use those names: they play the same history (the legacy manager is a front of <see cref="LegacyUndoBridge"/>), so a key
/// bound to <c>Undo</c> and a menu item bound to <c>edit.undo</c> do the same. The legacy ids open no run, and the Toolkit ids cannot be a former id of them (the catalog refuses a former id that is the id of another
/// command). Moving the key bindings to the new ids is a change of the key files and of the menus, which belongs to those steps.
/// </para>
/// <para>
/// <b>Refusals are shown.</b> A step that is blocked (an undo block of the editor) or that the level no longer fits does not run; the history answers it as data of a completed run, so the
/// bridge shows the reason to the user as a warning, as the legacy manager did, and the run still ends as completed.
/// </para>
/// <para>
/// The editor does not exist when the host builds its catalog, so every use of the history reads the editor when it is asked, and the surfaces are told of a change from the first use on.
/// </para>
/// </remarks>
public sealed class TombEditorUndoContributor : ICommandContributor, IDisposable
{
    /// <summary>The id of the undo command, which is the id that the Toolkit gives (<see cref="UndoCommandSet.UndoCommandId"/>).</summary>
    public const string UndoId = "edit.undo";

    /// <summary>The id of the redo command, which is the id that the Toolkit gives (<see cref="UndoCommandSet.RedoCommandId"/>).</summary>
    public const string RedoId = "edit.redo";

    private const string LegacyUndoId = "Undo";
    private const string LegacyRedoId = "Redo";

    private static readonly string[] s_notifiedIds = [UndoId, RedoId];

    private readonly EditorAccessor _editor;
    private readonly LegacyUndoTexts _texts = new();

    private CommandHost? _host;
    private LegacyUndoBridge? _listening;

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEditorUndoContributor"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor whose history the commands act on.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the English words.</param>
    public TombEditorUndoContributor(EditorAccessor editor, ILocalizationService? text = null)
    {
        _editor = editor;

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

    /// <summary>
    /// Tells whether a command id is one of the undo commands, under the id of the Toolkit or under the name of the legacy command; none of the four opens a run.
    /// </summary>
    /// <param name="commandId">The id.</param>
    /// <returns><see langword="true"/> for undo and redo.</returns>
    public static bool IsUndoOrRedo(string commandId)
        => commandId is UndoId or RedoId or LegacyUndoId or LegacyRedoId;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The notifier is not the command host, which owns the runners that the undo groups open on.</exception>
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        if (state is not CommandHost host)
            throw new InvalidOperationException("The undo commands are registered by the command host, which opens the undo groups of the runs.");

        _host = host;
        host.AddUndoGroupSource(BeginRun);

        return [CreateCommand(isUndo: true), CreateCommand(isUndo: false)];
    }

    private CommandDescriptor CreateCommand(bool isUndo)
    {
        return CommandDescriptor.Create<UndoCommandResult>(
                isUndo ? UndoId : RedoId,
                CommandKind.Action,
                async (_, cancellationToken) => await RunAsync(isUndo, cancellationToken))
            .WithTitle(_texts.Get(isUndo ? "EditUndo" : "EditRedo"))
            .WithCategory(CommandType.General.ToString())
            .WithAvailability(() => GetUnavailableReason(isUndo))
            .WithContextTitle(() => GetNextTitle(isUndo));
    }

    // The group of a run is a run of the bridge, which collects the pushes of the thread until the run ends: a push from a dialog that the command opened is in the run, whatever async context
    // the nested message loop of the dialog carries.
    private IDisposable? BeginRun(CommandDescriptor descriptor)
    {
        if (IsUndoOrRedo(descriptor.Id) || GetBridge() is not { } bridge)
            return null;

        return bridge.BeginRun(string.IsNullOrWhiteSpace(descriptor.Title) ? descriptor.Id : descriptor.Title);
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

        return new UndoCommandResult(result.Outcome, result.Description, result.Message);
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

    // The editor is read when it is asked for, never when the commands are created. The first time that the bridge of an editor is seen, the host starts to hear of its changes and the bridge
    // takes the words of the user's language.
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
