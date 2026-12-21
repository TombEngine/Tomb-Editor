#nullable enable

using System;
using TombEditor.Composition;
using TombEditor.Services;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Agent;

/// <summary>
/// Keeps the journal of the undo steps that agents make in a session of Tomb Editor (<see cref="AgentSessionJournal{TChanges}"/>), which <c>edit.session-summary</c> reads: it follows the
/// history of the editor (<see cref="LegacyUndoBridge.StepChanged"/>) and the agent session (<see cref="TombEditorAgentSession"/>).
/// </summary>
/// <remarks>
/// <para>
/// A step of an agent is recorded with what it changed (<see cref="UndoStepChanges"/>, read against the level when the step is recorded); an undo or a redo of any step and a step that
/// leaves the history are passed on, and the journal ignores the steps that it did not record. The history of the editor is attached by the undo contributor the first time it sees it
/// (<see cref="Attach"/>), before the first run of a command makes a step.
/// </para>
/// <para>
/// A session opens when the first agent connects or at the first step of an agent, whichever the UI thread sees first, and ends when the last agent leaves (<see cref="Follow"/>, which
/// the start of the bridge calls: the session depends on the command host, whose undo contributor depends on this class).
/// </para>
/// </remarks>
public sealed class TombEditorAgentSteps : IDisposable
{
    private readonly AgentSessionJournal<UndoStepChanges> _journal;
    private readonly EditorAccessor _editor;

    private LegacyUndoBridge? _bridge;
    private TombEditorAgentSession? _session;

    /// <summary>Initializes a new instance of the <see cref="TombEditorAgentSteps"/> class.</summary>
    /// <param name="journal">The journal of the steps.</param>
    /// <param name="editor">Gives the editor, whose level gives the slots of the rooms of a step.</param>
    public TombEditorAgentSteps(AgentSessionJournal<UndoStepChanges> journal, EditorAccessor editor)
    {
        _journal = journal;
        _editor = editor;
    }

    /// <summary>Follows the history of an editor; the history that was followed before is left.</summary>
    /// <param name="bridge">The history.</param>
    public void Attach(LegacyUndoBridge bridge)
    {
        if (ReferenceEquals(bridge, _bridge))
            return;

        Detach();
        _bridge = bridge;
        bridge.StepChanged += HandleStepChanged;
    }

    /// <summary>
    /// Follows the agent session: its start opens a session of the journal and its end ends it. Without a session to follow (a test), a session of the journal opens at the first step of
    /// an agent and never ends.
    /// </summary>
    /// <param name="session">The agent session of Tomb Editor.</param>
    public void Follow(TombEditorAgentSession session)
    {
        if (ReferenceEquals(session, _session))
            return;

        Unfollow();
        _session = session;
        session.Started += HandleStarted;
        session.Ended += HandleEnded;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Detach();
        Unfollow();
    }

    private void Detach()
    {
        if (_bridge is null)
            return;

        _bridge.StepChanged -= HandleStepChanged;
        _bridge = null;
    }

    private void Unfollow()
    {
        if (_session is null)
            return;

        _session.Started -= HandleStarted;
        _session.Ended -= HandleEnded;
        _session = null;
    }

    // The rooms of the step are given by their slots in the level of the editor that holds the history.
    private void Record(LegacyStepEventArgs e)
    {
        if (!_editor.IsAvailable)
            return;

        ILevelContext context = _editor.Current;

        _journal.Record(e.Step, e.Description, e.CommandId, UndoStepChanges.Of(e.Instances, context.Level));
    }

    private void HandleStarted(object? sender, EventArgs e)
        => _journal.Begin();

    private void HandleEnded(object? sender, EventArgs e)
        => _journal.End();

    private void HandleStepChanged(object? sender, LegacyStepEventArgs e)
    {
        switch (e.Change)
        {
            case LegacyStepChange.Recorded when e.Author == AgentRunOrigin.AgentAuthor:
                Record(e);
                break;

            case LegacyStepChange.Undone or LegacyStepChange.Redone:
                _journal.Played(e.Step, undo: e.Change is LegacyStepChange.Undone, e.Actor);
                break;

            case LegacyStepChange.Removed:
                _journal.Left(e.Step);
                break;
        }
    }
}
