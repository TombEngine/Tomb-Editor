#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombEditor.Triggers;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the changes of event sets, before anything of the edit is made.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="nodes">Checks and makes the nodes.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class EventSetCheck(LevelSession session, EventNodeCheck nodes, LevelEditRefusals refusals)
{
    private const int MaxCallCount = 99999;

    /// <summary>Checks the changes of the event sets, one after the other.</summary>
    /// <param name="edit">The edit.</param>
    /// <returns>The event sets that the level gets, or <see langword="null"/> when the edit changes none.</returns>
    /// <exception cref="LevelEditRefusedException">One of the changes is not possible.</exception>
    public EventSetsPlan? Check(LevelEdit edit)
    {
        if (!edit.Changes.Any(static change => change is AddEventSet or ChangeEventSet or DeleteEventSet))
            return null;

        LevelSettings settings = session.Level.Settings;

        List<NextEventSet> volumes = [.. settings.VolumeEventSets.Select(static set => new NextEventSet(set, set.Clone()))];
        List<NextEventSet> globals = [.. settings.GlobalEventSets.Select(static set => new NextEventSet(set, set.Clone()))];

        nodes.Prepare(settings);

        edit.ForEach<LevelChange>(change =>
        {
            if (change is (AddEventSet or ChangeEventSet or DeleteEventSet) && !settings.Engine.Objects.HasVolumes)
                throw refusals.Create("NoEventSets");

            switch (change)
            {
                case AddEventSet added:
                    Add(added.Set, GetAll(added.Set.Kind));
                    break;

                case ChangeEventSet changed:
                    List<NextEventSet> all = GetAll(changed.Set.Kind);

                    Change(Find(changed.Name, all), changed.Set, all);
                    break;

                case DeleteEventSet deleted:
                    GetAll(deleted.Kind).Remove(Find(deleted.Name, GetAll(deleted.Kind)));
                    break;
            }
        });

        // The editor puts the sets of a folder together when it changes one.
        return new EventSetsPlan(Order(volumes, settings.VolumeEventSets), Order(globals, settings.GlobalEventSets));

        List<NextEventSet> GetAll(EventSetKind kind)
        {
            refusals.CheckKnown<EventSetKind>(kind);

            return kind == EventSetKind.Global ? globals : volumes;
        }
    }

    private static List<NextEventSet> Order(List<NextEventSet> next, List<EventSet> now)
    {
        bool isSame = EventSetsSnapshot.AreSame(next.Select(static set => (set.Instance, set.Content)), now.Select(static set => (set, set)));

        return isSame ? next : EventSetOrder.Sort(next, static set => set.Content);
    }

    private NextEventSet Find(string name, List<NextEventSet> all)
        => all.FindAll(set => set.Content.Name == name) is [var found] ? found : throw refusals.Create("NoEventSet", name);

    private void Add(LevelEventSet given, List<NextEventSet> all)
    {
        EventSet added = given.Kind == EventSetKind.Global ? new GlobalEventSet() : new VolumeEventSet();
        var next = new NextEventSet(added, added.Clone());

        Rename(next.Content, given.Name, all);
        Change(next, given, all);
        all.Add(next);
    }

    private void Change(NextEventSet target, LevelEventSet given, List<NextEventSet> all)
    {
        EventSet set = target.Content;

        if (given.Name != set.Name)
            Rename(set, given.Name, all);

        if (given.Folder != set.Folder)
            set.Folder = string.Join(EventSetOrder.FolderSeparator, given.Folder.Split(EventSetOrder.FolderSeparator, StringSplitOptions.RemoveEmptyEntries));

        if (set is VolumeEventSet volume && given.Activators != (EventActivators)volume.Activators)
        {
            refusals.CheckKnown<EventActivators>(given.Activators);
            volume.Activators = (VolumeActivators)given.Activators;
        }

        if (given.Events.GroupBy(static script => script.Type).FirstOrDefault(static group => group.Count() > 1) is { } twice)
            throw refusals.Create("EventTwice", twice.Key);

        if (given.Events.FirstOrDefault(script => !set.Events.Keys.Any(type => type.ToString() == script.Type)) is { } unknown)
            throw refusals.Create("NoEvent", unknown.Type);

        foreach (EventType type in set.Events.Keys.ToList())
        {
            LevelEvent script = given.Events.FirstOrDefault(script => script.Type == type.ToString()) ?? new LevelEvent(type.ToString());

            // What stays is not checked, because an old level can hold what the editor would not make.
            if (!EventSetValues.AreSame(EventSetValues.Read(type, set.Events[type]), script))
                Change(set.Events[type], script);
        }
    }

    private void Rename(EventSet set, string name, List<NextEventSet> all)
    {
        if (string.IsNullOrEmpty(name))
            throw refusals.Create("EventSetNameEmpty");

        if (all.Exists(other => other.Content.Name == name))
            throw refusals.Create("EventSetNameTaken", name);

        // A new set has no name that somebody can have written.
        if (set.Name.Length > 0)
            EventSetNames.Replace(all.Select(static other => other.Content), set.Name, name);

        set.Name = name;
    }

    private void Change(Event target, LevelEvent script)
    {
        if (script.CallCount != target.CallCounter && script.CallCount is < 0 or > MaxCallCount)
            throw refusals.Create("SettingRange", nameof(script.CallCount), 0, MaxCallCount);

        target.Mode = script.UsesFunction ? EventSetMode.LevelScript : EventSetMode.NodeEditor;
        target.Function = script.Function;
        target.Argument = script.Argument;
        target.CallCounter = script.CallCount;
        target.Enabled = script.IsEnabled;
        target.Nodes = nodes.Create(script.Nodes);
    }
}

/// <summary>An event set that the level has after an edit.</summary>
/// <param name="Instance">The set of the level, or the one that joins it.</param>
/// <param name="Content">A copy with the content that it gets.</param>
internal sealed record NextEventSet(EventSet Instance, EventSet Content);

/// <summary>The event sets that the level has after an edit.</summary>
/// <param name="Volumes">Those for volumes.</param>
/// <param name="Globals">The global ones.</param>
internal sealed record EventSetsPlan(IReadOnlyList<NextEventSet> Volumes, IReadOnlyList<NextEventSet> Globals)
{
    /// <summary>Gets the state of the level with these event sets.</summary>
    /// <param name="now">The state that the level has.</param>
    /// <returns>The state, whose <see cref="EventSetsSnapshot.Restore"/> makes the change.</returns>
    public EventSetsSnapshot Apply(EventSetsSnapshot now)
        => now.With(Globals.Select(static set => (set.Instance, set.Content)), Volumes.Select(static set => (set.Instance, set.Content)));
}
