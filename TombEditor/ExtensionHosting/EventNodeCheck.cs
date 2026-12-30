#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the nodes that an extension gives to an event, and makes them.
/// </summary>
/// <param name="settings">The settings of the user, which have the look of new nodes.</param>
/// <param name="refusals">Says why a node is refused.</param>
internal sealed class EventNodeCheck(ISettings settings, LevelEditRefusals refusals)
{
    // The files and the scripts of the nodes are written node by node into the depth, and a level with more of them could not be saved.
    private const int MaxDepth = 500;
    private const int MaxNodes = 10000;
    private const int MaxPosition = 256;
    private const int MinWidth = 128;
    private const int MaxWidth = 1024;

    // About how much room a node takes on the canvas, in steps of its grid.
    private const float NodeHeight = 20.0f;

    private HashSet<string> _kept = [];
    private int _count;

    /// <summary>Notes which functions the level uses, because nodes with a function that no catalog has can only be kept and copied.</summary>
    /// <param name="level">The settings of the level.</param>
    public void Prepare(LevelSettings level)
        => _kept = [.. level.AllEventSets.SelectMany(static set => set.Events.Values).SelectMany(static script => TriggerNode.LinearizeNodes(script.Nodes)).Select(static node => node.Function)];

    /// <summary>Checks the nodes of an event and makes them.</summary>
    /// <param name="given">The first node of each chain.</param>
    /// <returns>The nodes of the level.</returns>
    /// <exception cref="LevelEditRefusedException">One of the nodes is not possible.</exception>
    public List<TriggerNode> Create(IReadOnlyList<EventNode> given)
    {
        List<TriggerNode> chains = [];
        var place = new Vector2(MaxPosition / 4.0f, MaxPosition);

        _count = 0;

        foreach (EventNode node in given)
        {
            chains.Add(Create(node, null, place, 1));

            // The next chain comes below this one, so that the game runs them in the order of the list.
            place.Y = Math.Max(0, TriggerNode.LinearizeNodes([chains[^1]]).Min(static made => made.ScreenPosition.Y) - NodeHeight);
        }

        return chains;
    }

    private TriggerNode Create(EventNode given, TriggerNode? previous, Vector2 place, int depth)
    {
        if (depth > MaxDepth || ++_count > MaxNodes)
            throw refusals.Create("TooManyNodes", MaxDepth, MaxNodes);

        if (given.Else is not null && !given.IsCondition)
            throw refusals.Create("NodeKind", given.Function);

        if (given.Width is < MinWidth or > MaxWidth)
            throw refusals.Create("SettingRange", nameof(given.Width), MinWidth, MaxWidth);

        if (given.Position is { } position && !IsWithin(position))
            throw refusals.Create("SettingRange", nameof(given.Position), 0, MaxPosition);

        TriggerNode node = given.IsCondition ? new TriggerNodeCondition() : new TriggerNodeAction();

        node.Name = given.Title;
        node.Function = given.Function;
        node.Size = given.Width ?? NodeEditorOptions.FromSettings(settings).DefaultNodeWidth;
        node.Color = given.Color ?? NodeViewModel.GetDefaultColor(given.IsCondition);
        node.Locked = given.IsLocked;
        node.ScreenPosition = given.Position ?? place;
        node.Previous = previous;

        SetArguments(node, given);

        Vector2 below = node.ScreenPosition with { Y = Math.Max(0, node.ScreenPosition.Y - NodeHeight) };
        float side = node.Size / (float)NodeEditorOptions.FromSettings(settings).GridStep + 2;

        if (given.Next is not null)
            node.Next = Create(given.Next, node, below, depth + 1);

        if (given.Else is not null)
            ((TriggerNodeCondition)node).Else = Create(given.Else, node, below with { X = Math.Min(MaxPosition, below.X + side) }, depth + 1);

        return node;
    }

    private void SetArguments(TriggerNode node, EventNode given)
    {
        if (given.Values.GroupBy(static value => value.Name).FirstOrDefault(static group => group.Count() > 1) is { } twice)
            throw refusals.Create("ArgumentTwice", twice.Key, given.Function);

        node.Arguments.AddRange(given.Values.Select(static value => new TriggerNodeArgument { Name = value.Name, Value = value.Value }));

        if (given.Function.Length == 0)
            return;

        if (ScriptingUtils.NodeFunctions.FirstOrDefault(function => function.Signature == given.Function) is not { } function)
        {
            if (!_kept.Contains(given.Function))
                throw refusals.Create("NoNodeFunction", given.Function);

            return;
        }

        if (function.Conditional != given.IsCondition)
            throw refusals.Create("NodeKind", given.Function);

        if (given.Values.FirstOrDefault(value => !function.Arguments.Exists(argument => argument.Name == value.Name)) is { } unknown)
            throw refusals.Create("NoArgument", given.Function, unknown.Name);

        // The same that a level gets when it is opened.
        node.FixArguments(function);
    }

    private static bool IsWithin(Vector2 position)
        => position.X is >= 0 and <= MaxPosition && position.Y is >= 0 and <= MaxPosition;
}
