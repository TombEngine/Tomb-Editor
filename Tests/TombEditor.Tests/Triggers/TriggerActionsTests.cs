using TombEditor.Tests.Infrastructure;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Triggers;

/// <summary>The actions that add triggers and that delete event sets: what each tells and in which order, and which leave an undo step.</summary>
/// <remarks>The goldens are the files of <c>Triggers/Goldens</c>.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class TriggerActionsTests
{
    [TestMethod]
    public void NewTriggers()
    {
        var log = new ActionLog("Triggers");
        var area = new RectangleInt2(2, 3, 4, 5);

        log.Write("one trigger", static s => { }, s => s.Workspace.Get<TriggerPlacing>().Place(s.Room3, area, [new TriggerInstance(new RectangleInt2(1, 1, 1, 1))]));
        log.Write("two triggers", static s => s.Workspace.Selection.SelectObject(s.Camera), s => s.Workspace.Get<TriggerPlacing>().Place(s.Room3, area, [
            new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = s.Camera },
            new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = s.FarCamera, TriggerType = TriggerType.Pad }
        ]));

        log.Verify();
    }

    [TestMethod]
    public void DeletedEventSets()
    {
        var log = new ActionLog("Triggers");

        foreach (bool recordUndo in new[] { true, false })
        {
            log.Write($"of volumes, undo {recordUndo}", static s =>
            {
                var set = new VolumeEventSet { Name = "Door" };

                s.Level.Settings.VolumeEventSets.Add(set);
                s.Level.Settings.VolumeEventSets.Add(new VolumeEventSet { Name = "Other" });
                s.Room1.AddObject(s.Level, new BoxVolumeInstance { EventSet = set });
                s.Room2.AddObject(s.Level, new SphereVolumeInstance { EventSet = s.Level.Settings.VolumeEventSets[1] });
                s.Room3.AddObject(s.Level, new SphereVolumeInstance { EventSet = set });
            }, s =>
            {
                s.Workspace.Get<EventSetDeletion>().Delete(s.Level.Settings.VolumeEventSets[0], recordUndo);

                return string.Join(", ", s.Level.GetAllObjects().OfType<VolumeInstance>().Select(static volume => volume.EventSet?.Name ?? "none"))
                    + "; " + string.Join(", ", s.Level.Settings.VolumeEventSets.Select(static set => set.Name));
            }, TRVersion.Game.TombEngine);
            log.Write($"global, undo {recordUndo}", static s => s.Level.Settings.GlobalEventSets.Add(new GlobalEventSet { Name = "Start" }), s =>
            {
                s.Workspace.Get<EventSetDeletion>().Delete(s.Level.Settings.GlobalEventSets[0], recordUndo);
                return s.Level.Settings.GlobalEventSets.Count;
            }, TRVersion.Game.TombEngine);
        }

        log.Write("that the level does not have", static s => { }, static s => s.Workspace.Get<EventSetDeletion>().Delete(new GlobalEventSet { Name = "Stranger" }), TRVersion.Game.TombEngine);
        log.Write("nothing", static s => { }, static s => s.Workspace.Get<EventSetDeletion>().Delete(null), TRVersion.Game.TombEngine);

        log.Verify();
    }
}
