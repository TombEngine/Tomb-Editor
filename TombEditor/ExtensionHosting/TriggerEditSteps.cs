#nullable enable

using System.Linq;
using TombEditor.Documents;
using TombEditor.Triggers;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Changes and adds the triggers of an edit that was checked, with the undo steps that the same work by hand has.
/// </summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="placing">Puts new triggers on their sectors.</param>
internal sealed class TriggerEditSteps(ILevelDocument document, EditorUndoManager history, TriggerPlacing placing)
{
    /// <summary>Lets go of the objects that are deleted next, so that the triggers which get another target do not go with them. The new target can be an object that is not there yet.</summary>
    /// <param name="plan">The changes of the edit.</param>
    public void Detach(LevelEditPlan plan)
    {
        if (plan.Deletions.Count == 0)
            return;

        foreach (TriggerChangePlan change in plan.Triggers.Changes)
        {
            TriggerInstance trigger = plan.Structure.GetCurrent(change.Trigger);
            TriggerState now = TriggerState.Of(trigger);

            if (!now.PointsAt.Any(target => plan.Deletions.Contains(target)))
                continue;

            Push(trigger);
            (now with { Target = null, Timer = null, Extra = null }).Write(trigger);
        }
    }

    /// <summary>Changes and adds the triggers, once all objects and rooms of the edit are there.</summary>
    /// <param name="plan">The changes of the edit.</param>
    public void Run(LevelEditPlan plan)
    {
        foreach (TriggerChangePlan change in plan.Triggers.Changes)
        {
            TriggerInstance trigger = plan.Structure.GetCurrent(change.Trigger);
            Room room = trigger.Room;

            Push(trigger);
            change.State.Write(trigger);

            if (change.Area is { } area && area != trigger.Area)
            {
                ObjectStateCaptures.MoveTrigger(room, trigger, area);
                document.AnnounceRoomSectorPropertiesChange(room);
            }

            document.AnnounceObjectChange(trigger, ObjectChangeType.Change);
        }

        foreach ((Room room, TriggerInstance trigger) in plan.Triggers.Additions)
            placing.Place(room, trigger.Area, [trigger]);
    }

    private void Push(TriggerInstance trigger)
        => history.Push(new ObjectStateUndoInstance(history, trigger, ObjectStateCaptures.Trigger(trigger)));
}
