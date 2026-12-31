using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Triggers;

namespace TombEditor.Triggers;

/// <summary>The triggers that the user adds for a selected object: one for the object, or one for each moveable of a group. The user edits the first one before the others are made after it.</summary>
public sealed class NewTriggers
{
    // The objects of the triggers after the first.
    private readonly IReadOnlyList<ObjectInstance?> _otherTargets;
    private readonly bool _hasTypeOfTarget;

    private NewTriggers(TriggerInstance first, IReadOnlyList<ObjectInstance?> otherTargets, bool hasTypeOfTarget)
    {
        First = first;
        _otherTargets = otherTargets;
        _hasTypeOfTarget = hasTypeOfTarget;
    }

    /// <summary>Gets the first trigger, which the user edits.</summary>
    public TriggerInstance First { get; }

    /// <summary>Plans the triggers for an object.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="area">The sectors of the triggers.</param>
    /// <param name="target">The object, or <see langword="null"/> for a trigger without one. A trigger without a target is also planned for an object that triggers do not point at.</param>
    /// <param name="usesTypeOfTarget">
    /// Whether a switch, a key hole or a bridge gives the first trigger its type. The first of these objects in a group is then the object of the first trigger.
    /// </param>
    /// <returns>The plan.</returns>
    public static NewTriggers For(LevelSettings settings, RectangleInt2 area, ObjectInstance? target, bool usesTypeOfTarget)
    {
        IEnumerable<ObjectInstance?> targets = target is ObjectGroup group && group.Any(static member => member is MoveableInstance) ? group.OfType<MoveableInstance>() : [target];

        // The sort is stable, so objects of the same kind keep their order.
        ObjectInstance?[] sorted = [.. targets.OrderByDescending(each => TypeOf(each) is not null)];

        var first = new TriggerInstance(area);
        TriggerType? type = TypeOf(sorted[0]);

        if (type is { } known)
            first.TriggerType = known;

        PointAt(first, sorted[0], settings);

        return new(first, sorted[1..], type is not null);

        TriggerType? TypeOf(ObjectInstance? each)
            => usesTypeOfTarget && each is MoveableInstance moveable ? TriggerTypeDefaults.OfMoveable(settings.GameVersion, moveable.WadObjectId.TypeId) : null;
    }

    /// <summary>
    /// Makes the other triggers after the first one, as the user left it. They are plain triggers when the first one started with the type of its object. When the user pointed the first one at
    /// something of another kind, there are no others.
    /// </summary>
    /// <returns>All the triggers, the first one first.</returns>
    public IReadOnlyList<TriggerInstance> Complete()
    {
        List<TriggerInstance> triggers = [First];

        foreach (ObjectInstance? target in _otherTargets)
        {
            if (First.Target.GetType() != target!.GetType())
                break;

            var trigger = (TriggerInstance)First.Clone(First.Area);

            if (_hasTypeOfTarget)
                trigger.TriggerType = TriggerType.Trigger;

            trigger.Target = target;
            triggers.Add(trigger);
        }

        return triggers;
    }

    private static void PointAt(TriggerInstance trigger, ObjectInstance? target, LevelSettings settings)
    {
        switch (target)
        {
            case MoveableInstance:
                trigger.TargetType = TriggerTargetType.Object;
                trigger.Target = target;
                break;

            case FlybyCameraInstance:
                trigger.TargetType = TriggerTargetType.FlyByCamera;
                trigger.Target = target;
                break;

            case CameraInstance:
                trigger.TargetType = TriggerTargetType.Camera;
                trigger.Target = target;
                break;

            case SinkInstance:
                trigger.TargetType = TriggerTargetType.Sink;
                trigger.Target = target;
                break;

            case VolumeInstance { EventSet: { } eventSet } when settings.Engine.Objects.HasVolumes:
                trigger.TargetType = TriggerTargetType.VolumeEvent;
                trigger.Target = new TriggerParameterString(eventSet.Name);
                break;

            case StaticInstance when settings.Engine.Triggers.FlipEffects == FlipEffectSet.Extended:
                trigger.TargetType = TriggerTargetType.FlipEffect;
                trigger.Target = new TriggerParameterUshort(160); // The effect takes the static mesh from the timer.
                trigger.Timer = target;
                break;
        }
    }
}
