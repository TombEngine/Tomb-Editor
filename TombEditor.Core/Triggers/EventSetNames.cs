using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombEditor.Triggers;

/// <summary>The names by which the nodes of event sets name other event sets.</summary>
public static class EventSetNames
{
    private static readonly ArgumentType[] s_eventSetArguments = [ArgumentType.VolumeEventSets, ArgumentType.GlobalEventSets];

    /// <summary>Lets the nodes of event sets follow the new name of an event set.</summary>
    /// <param name="sets">The event sets whose nodes change.</param>
    /// <param name="oldName">The name that the event set had.</param>
    /// <param name="newName">The name that it gets.</param>
    public static void Replace(IEnumerable<EventSet> sets, string oldName, string newName)
    {
        foreach (TriggerNode node in sets.SelectMany(static set => set.Events.Values).SelectMany(static script => TriggerNode.LinearizeNodes(script.Nodes)))
        {
            foreach (ArgumentType type in s_eventSetArguments)
            {
                // The first function of the name that takes a set of this kind says which arguments are names of sets.
                NodeFunction? function = ScriptingUtils.NodeFunctions.FirstOrDefault(each => each.Signature == node.Function && each.Arguments.Any(argument => argument.Type == type));

                for (int i = 0; i < node.Arguments.Count && i < function?.Arguments.Count; i++)
                {
                    if (function.Arguments[i].Type == type && TextExtensions.Unquote(node.Arguments[i].Value) == oldName)
                        node.Arguments[i] = new TriggerNodeArgument { Name = node.Arguments[i].Name, Value = TextExtensions.Quote(newName) };
                }
            }
        }
    }
}
