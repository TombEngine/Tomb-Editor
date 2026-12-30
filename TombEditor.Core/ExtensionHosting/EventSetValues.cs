#nullable enable

using System;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Turns the event sets of a level and the functions of their nodes into what extensions see.
/// </summary>
public static class EventSetValues
{
    // Two records with lists are equal only with the same list.
    private static readonly EventNode[] s_noNodes = [];
    private static readonly EventNodeValue[] s_noValues = [];

    /// <summary>Reads an event set.</summary>
    /// <param name="set">The event set of the level.</param>
    /// <returns>The copy.</returns>
    public static LevelEventSet Read(EventSet set) => new(set is GlobalEventSet ? EventSetKind.Global : EventSetKind.Volume, set.Name ?? string.Empty)
    {
        Folder = set.Folder ?? string.Empty,
        Activators = set is VolumeEventSet volume ? (EventActivators)volume.Activators : EventActivators.None,
        Events = [.. set.Events.Select(static pair => Read(pair.Key, pair.Value))]
    };

    /// <summary>Reads an event.</summary>
    /// <param name="type">When it happens.</param>
    /// <param name="script">The event of the level.</param>
    /// <returns>The copy.</returns>
    public static LevelEvent Read(EventType type, Event script) => new(type.ToString())
    {
        UsesFunction = script.Mode == EventSetMode.LevelScript,
        Function = script.Function ?? string.Empty,
        Argument = script.Argument ?? string.Empty,
        Nodes = [.. script.Nodes.Select(Read)],
        CallCount = script.CallCounter,
        IsEnabled = script.Enabled
    };

    /// <summary>Reads a function that a node can have.</summary>
    /// <param name="function">The function of a catalog.</param>
    /// <returns>The copy.</returns>
    public static NodeFunctionInfo Read(NodeFunction function) => new(function.Signature, function.Name)
    {
        Section = function.Section ?? string.Empty,
        Description = function.Description ?? string.Empty,
        IsCondition = function.Conditional,
        Arguments = [.. function.Arguments.Select(static argument => new NodeArgumentInfo(argument.Name, argument.Type.ToString(), argument.DefaultValue)
        {
            Description = argument.Description,
            Choices = [.. argument.CustomEnumeration]
        })],
        Events = [.. Enum.GetValues<EventType>().Where(type => !function.IsUnsupported(type)).Select(static type => type.ToString())]
    };

    /// <summary>Tells whether two events are the same, with the same nodes.</summary>
    /// <param name="first">The first one.</param>
    /// <param name="second">The second one.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    public static bool AreSame(LevelEvent first, LevelEvent second)
        => first with { Nodes = s_noNodes } == second with { Nodes = s_noNodes } && first.Nodes.Count == second.Nodes.Count && first.Nodes.Zip(second.Nodes).All(static pair => AreSame(pair.First, pair.Second));

    private static bool AreSame(EventNode? first, EventNode? second)
    {
        if (first is null || second is null)
            return first is null && second is null;

        return first with { Values = s_noValues, Next = null, Else = null } == second with { Values = s_noValues, Next = null, Else = null }
            && first.Values.SequenceEqual(second.Values) && AreSame(first.Next, second.Next) && AreSame(first.Else, second.Else);
    }

    private static EventNode Read(TriggerNode node) => new(node.Function ?? string.Empty)
    {
        IsCondition = node is TriggerNodeCondition,
        Values = [.. node.Arguments.Select(static argument => new EventNodeValue(argument.Name ?? string.Empty, argument.Value ?? string.Empty))],
        Next = node.Next is { } next ? Read(next) : null,
        Else = node is TriggerNodeCondition { Else: { } other } ? Read(other) : null,
        Title = node.Name ?? string.Empty,
        Position = node.ScreenPosition,
        Width = node.Size,
        Color = node.Color,
        IsLocked = node.Locked
    };
}
