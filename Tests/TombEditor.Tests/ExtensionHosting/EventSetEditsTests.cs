using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Infrastructure;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The event sets that an edit adds, changes and deletes, next to the same work in the event set editor.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EventSetEditsTests
{
    private const string Runs = "RunEventSet";

    [TestMethod]
    public void AnEditIsTheSameAsTheEventSetEditor()
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            using LevelEditRig edited = CreateRig();
            using LevelEditRig worked = CreateRig();
            string before = edited.Save();
            LevelEventSet hall = Read(edited, "Hall");

            // The order is that of the list: the sets of one folder come together.
            LevelEditOutcome outcome = edited.Apply(
                new DeleteEventSet(EventSetKind.Volume, "Cellar"),
                new ChangeEventSet("Hall", hall with { Name = "Entry", Activators = EventActivators.Player | EventActivators.Statics }),
                new AddEventSet(new LevelEventSet(EventSetKind.Volume, "Trap")
                {
                    Folder = "Up",
                    Events = [new LevelEvent("OnVolumeEnter") { UsesFunction = true, Function = "Spring", Argument = "3", CallCount = 2 }, new LevelEvent("OnVolumeLeave") { Nodes = [Node("wolf")], IsEnabled = false }]
                }));

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
            Work(worked);

            string after = edited.Save();

            Assert.AreNotEqual(before, after);
            Assert.AreEqual("Hall,Entry,Attic,Trap", "Hall," + string.Join(",", edited.Level.Settings.VolumeEventSets.Select(static set => set.Name)));
            Assert.AreEqual(Describe(worked), Describe(edited));
            Assert.AreEqual(worked.Save(), after);
            Assert.IsTrue(edited.Workspace.Document.HasUnsavedChanges);

            edited.Workspace.Undo.Undo();
            Assert.IsFalse(edited.Workspace.Undo.UndoPossible);
            Assert.AreEqual(before, edited.Save());
            edited.Workspace.Undo.Redo();
            Assert.AreEqual(after, edited.Save());
        });

    private static void Work(LevelEditRig rig)
    {
        var window = rig.Workspace.MakeTool<EventSetEditorWindowViewModel>(false);
        List<EventSet> sets = rig.Level.Settings.VolumeEventSets;

        window.SelectedSet = sets.Single(static set => set.Name == "Cellar");
        window.DeleteSetCommand.Execute(null);
        window.SelectedSet = sets.Single(static set => set.Name == "Hall");
        window.Name = "Entry";
        window.ActivatorStatics = true;
        window.SelectedSet = sets.Single(static set => set.Name == "Attic");
        window.NewSetCommand.Execute(null);
        window.Name = "Trap";
        window.SelectedEventType = EventType.OnVolumeEnter;
        window.IsLevelScriptMode = true;
        window.CurrentEvent!.Function = "Spring";
        window.CurrentEvent.Argument = "3";
        window.CurrentEvent.CallCounter = 2;
        window.SelectedEventType = EventType.OnVolumeLeave;
        window.CurrentEventEnabled = false;
        window.NodeEditor!.AddActionNodeCommand.Execute(null);

        TriggerNode node = window.CurrentEvent.Nodes.Single();

        node.Name = "Stop";
        node.Function = "DisableMoveable";
        node.Arguments.Clear();
        node.Arguments.Add(new TriggerNodeArgument { Name = "moveableName", Value = "\"wolf\"" });
        node.ScreenPosition = new Vector2(64, 200);

        // The window keeps which event it shows of a set.
        window.SelectedEventType = EventType.OnVolumeEnter;
        window.OkCommand.Execute(null);
        window.OnWindowClosed();
    }

    [TestMethod]
    public void AVolumeOfTheEditCanNameItsEventSet_AndADeletedOneIsTakenFromItsVolumes()
    {
        using LevelEditRig rig = CreateRig();
        var volume = rig.Hall.Objects.OfType<VolumeInstance>().Single();
        string before = rig.Save();

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(
            new AddObject(LevelObjectKind.Volume, rig.IdOf(rig.Hall), new Vector3(1536, 0, 1536)) { Settings = new VolumeSettings { EventSet = "New" } },
            new AddEventSet(new LevelEventSet(EventSetKind.Volume, "New")),
            new DeleteEventSet(EventSetKind.Volume, "Hall")).Kind);

        List<EventSet> sets = rig.Level.Settings.VolumeEventSets;

        Assert.IsNull(volume.EventSet);
        Assert.AreSame(sets.Single(static set => set.Name == "New"), rig.Hall.Objects.OfType<VolumeInstance>().Last().EventSet);

        string after = rig.Save();

        rig.Workspace.Undo.Undo();
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
        Assert.AreEqual(before, rig.Save());
        rig.Workspace.Undo.Redo();
        Assert.AreEqual(after, rig.Save());

        // A name that the edit takes away cannot be given.
        LevelEditOutcome gone = rig.Apply(
            new ChangeObject(rig.IdOf(rig.Hall.Objects.OfType<VolumeInstance>().Last())) { Settings = new VolumeSettings { EventSet = "New" } },
            new ChangeEventSet("New", new LevelEventSet(EventSetKind.Volume, "Newer")));

        Assert.AreEqual((RefusalKind.NotPossible, 0), (gone.Refusal, gone.RefusedChange));
        Assert.AreEqual(after, rig.Save());
    }

    [TestMethod]
    public void WhatWasReadCanBeWrittenAgain_AlsoNodesOfAMissingExtension()
    {
        using LevelEditRig rig = CreateRig();
        VolumeEventSet attic = (VolumeEventSet)rig.Level.Settings.VolumeEventSets.Single(static set => set.Name == "Attic");
        var condition = new TriggerNodeCondition { Function = "SomeoneIsOpen", Name = "Open?", Size = 90, ScreenPosition = new Vector2(3, 4) };
        TriggerNodeAction other = new() { Function = "DisableMoveable" };

        condition.Arguments.Add(new TriggerNodeArgument { Name = "door", Value = "1" });
        condition.Next = new TriggerNodeAction { Function = Runs, Previous = condition };
        condition.Else = other;
        other.Previous = condition;
        attic.Events[EventType.OnVolumeInside].Nodes.Add(condition);
        attic.Events[EventType.OnVolumeInside].CallCounter = -5;

        string before = rig.Save();
        LevelEventSets read = rig.Services.GetForExtension<ILevelEventSets>().ReadAsync().Result!;

        Assert.AreEqual(rig.Extension.Revision, read.Revision);
        Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply([.. read.Sets.Select(static set => new ChangeEventSet(set.Name, set))]).Kind);

        LevelEventSet set = read.Sets.Single(static set => set.Name == "Attic");
        EventNode shown = set.Events.Single(static script => script.Type == "OnVolumeInside").Nodes.Single();

        Assert.AreEqual(("SomeoneIsOpen", true, Runs, "DisableMoveable"), (shown.Function, shown.IsCondition, shown.Next!.Function, shown.Else!.Function));

        // The rest of the set can change, and the node can be used again.
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(
            new ChangeEventSet("Attic", set with { Folder = "Down/Deep" }),
            new AddEventSet(new LevelEventSet(EventSetKind.Volume, "Copy") { Events = [new LevelEvent("OnVolumeEnter") { Nodes = [shown with { Width = 200 }] }] })).Kind);

        Event script = attic.Events[EventType.OnVolumeInside];

        Assert.IsTrue(script.Nodes.Single().HasSameContent(condition));
        Assert.AreEqual(-5, script.CallCounter);
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
    }

    [TestMethod]
    public void NodesWithoutAPlace_LieBelowEachOther_AndMissingValuesGetTheDefault()
    {
        using LevelEditRig rig = CreateRig();
        NodeFunctionInfo function = rig.Services.GetForExtension<ILevelEventSets>().Functions.First(static function => !function.IsCondition && function.Arguments.Any(static argument => argument.Default.Length > 0));
        EventNode plain = new(function.Name);

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new AddEventSet(new LevelEventSet(EventSetKind.Global, "Start") { Events = [new LevelEvent("OnLevelStart") { Nodes = [plain with { Next = plain }, plain] }] })).Kind);

        List<TriggerNode> nodes = rig.Level.Settings.GlobalEventSets.Single().Events[EventType.OnLevelStart].Nodes;

        Assert.AreEqual(2, nodes.Count);
        Assert.IsTrue(nodes[0].ScreenPosition.Y > nodes[0].Next.ScreenPosition.Y && nodes[0].Next.ScreenPosition.Y > nodes[1].ScreenPosition.Y);
        Assert.AreSame(nodes[0], nodes[0].Next.Previous);
        CollectionAssert.AreEqual(function.Arguments.Select(static argument => (argument.Name, argument.Default)).ToArray(), nodes[1].Arguments.Select(static argument => (argument.Name, argument.Value)).ToArray());
    }

    [TestMethod]
    public void WhatTheLevelCannotHaveIsRefusedAndNothingChanges()
    {
        using LevelEditRig rig = CreateRig();
        string before = rig.Save();
        EventNode deep = Node("wolf");

        for (int i = 0; i < 500; i++)
            deep = deep with { Next = deep };

        (string Why, LevelChange Change)[] refused =
        [
            ("has an event set 'Hall' already", new AddEventSet(new LevelEventSet(EventSetKind.Volume, "Hall"))),
            ("has an event set 'Attic' already", new ChangeEventSet("Hall", new LevelEventSet(EventSetKind.Volume, "Attic"))),
            ("needs a name", new AddEventSet(new LevelEventSet(EventSetKind.Volume, string.Empty))),
            ("no event set 'Hall'", new DeleteEventSet(EventSetKind.Global, "Hall")),
            ("no event 'OnLoop'", With(new LevelEvent("OnLoop"))),
            ("'OnVolumeEnter' twice", With(new LevelEvent("OnVolumeEnter"), new LevelEvent("OnVolumeEnter"))),
            ("CallCount has to be", With(new LevelEvent("OnVolumeEnter") { CallCount = 100000 })),
            ("no EventActivators", new AddEventSet(new LevelEventSet(EventSetKind.Volume, "Next") { Activators = (EventActivators)64 })),
            ("the function 'Nothing'", With(new EventNode("Nothing"))),
            ("no argument 'door'", With(Node("wolf") with { Values = [new("door", "1")] })),
            ("'moveableName' of the function 'DisableMoveable' twice", With(Node("wolf") with { Values = [new("moveableName", "1"), new("moveableName", "2")] })),
            ("wrong kind", With(Node("wolf") with { IsCondition = true })),
            ("wrong kind", With(Node("wolf") with { Else = Node("wolf") })),
            ("Position has to be", With(Node("wolf") with { Position = new Vector2(0, 257) })),
            ("Width has to be", With(Node("wolf") with { Width = 100 })),
            ("500 nodes in a row", With(deep))
        ];

        foreach ((string why, LevelChange change) in refused)
        {
            LevelEditOutcome outcome = rig.Apply(change);

            Assert.AreEqual((RefusalKind.NotPossible, 0), (outcome.Refusal, outcome.RefusedChange), why);
            StringAssert.Contains(outcome.Reason, why);
            Assert.AreEqual(before, rig.Save(), why);
        }

        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);

        using var classic = new LevelEditRig();

        StringAssert.Contains(classic.Apply(new AddEventSet(new LevelEventSet(EventSetKind.Volume, "Hall"))).Reason, "no event sets");
    }

    private static string Describe(LevelEditRig rig)
        => string.Join("\n", rig.Level.Settings.VolumeEventSets.Select(static set => $"{set.Name}|{set.Folder}|{((VolumeEventSet)set).Activators}|{set.LastUsedEvent}|{string.Join("|", EventSetValues.Read(set).Events.Select(static script => $"{script with { Nodes = [] }} {string.Join(",", script.Nodes)}"))}"));

    private static ChangeEventSet With(EventNode node)
        => With(new LevelEvent("OnVolumeEnter") { Nodes = [node] });

    private static ChangeEventSet With(params LevelEvent[] events)
        => new("Hall", new LevelEventSet(EventSetKind.Volume, "Hall") { Events = events });

    private static EventNode Node(string moveable)
        => new("DisableMoveable") { Title = "Stop", Values = [new("moveableName", $"\"{moveable}\"")], Position = new Vector2(64, 200) };

    private static LevelEventSet Read(LevelEditRig rig, string name)
        => rig.Services.GetForExtension<ILevelEventSets>().ReadAsync().Result!.Sets.Single(set => set.Name == name);

    // The sets Hall, Cellar and Attic. A volume runs Hall, and a node of Attic names it.
    private static LevelEditRig CreateRig()
    {
        var rig = new LevelEditRig(TRVersion.Game.TombEngine);
        var hall = new VolumeEventSet { Name = "Hall" };
        var attic = new VolumeEventSet { Name = "Attic", Folder = "Up" };
        var node = new TriggerNodeAction { Function = Runs };

        node.Arguments.AddRange(
        [
            new TriggerNodeArgument { Name = "setName", Value = "\"Hall\"" },
            new TriggerNodeArgument { Name = "eventType", Value = "0" },
            new TriggerNodeArgument { Name = "activator", Value = "\"wolf\"" }
        ]);
        attic.Events[EventType.OnVolumeEnter].Nodes.Add(node);
        rig.Level.Settings.VolumeEventSets.AddRange([hall, new VolumeEventSet { Name = "Cellar" }, attic]);
        rig.Hall.AddObject(rig.Level, new BoxVolumeInstance { EventSet = hall });
        rig.Workspace.Document.MarkSaved();

        return rig;
    }
}
