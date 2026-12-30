using System.Globalization;
using System.Text;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombEditor.Tests.Undo;

/// <summary>
/// A deterministic text of the event sets, collapsed folders and volumes of a level. Identity is not part of it,
/// the tests check that separately. A shared level dump can replace it later.
/// </summary>
internal static class EventSetFingerprint
{
    public static string Of(Level level)
    {
        var settings = level.Settings;
        var text = new StringBuilder();

        AppendSets(text, "global", settings.GlobalEventSets);
        AppendSets(text, "volume", settings.VolumeEventSets);
        text.AppendLine("collapsed global: " + string.Join(",", settings.CollapsedGlobalEventSetFolders.Order()));
        text.AppendLine("collapsed volume: " + string.Join(",", settings.CollapsedVolumeEventSetFolders.Order()));

        foreach (var volume in level.GetAllObjects().OfType<VolumeInstance>())
        {
            int index = volume.EventSet is null ? -1 : settings.VolumeEventSets.FindIndex(set => ReferenceEquals(set, volume.EventSet));

            text.AppendLine($"volume {volume.Room?.Name}/{volume.Position}: set {index}, enabled {volume.Enabled}, adjacent {volume.DetectInAdjacentRooms}");
        }

        return text.ToString();
    }

    private static void AppendSets(StringBuilder text, string label, List<EventSet> sets)
    {
        for (int i = 0; i < sets.Count; i++)
        {
            var set = sets[i];

            text.AppendLine($"{label} {i}: {set.GetType().Name} '{set.Name}' folder '{set.Folder}' last {set.LastUsedEvent}");

            if (set is VolumeEventSet volumeSet)
                text.AppendLine($"  activators {volumeSet.Activators}");

            foreach (var (type, evt) in set.Events.OrderBy(pair => pair.Key))
            {
                text.AppendLine($"  {type}: {evt.Mode} '{evt.Function}' '{evt.Argument}' {evt.NodePosition.ToString("R", CultureInfo.InvariantCulture)} calls {evt.CallCounter} enabled {evt.Enabled}");

                foreach (var node in evt.Nodes)
                {
                    text.AppendLine("   first node");
                    AppendNode(text, node, 4);
                }
            }
        }
    }

    private static void AppendNode(StringBuilder text, TriggerNode? node, int indent)
    {
        for (; node is not null; node = node.Next)
        {
            string arguments = string.Join(",", node.Arguments.Select(argument => argument.Name + "=" + argument.Value));

            text.AppendLine($"{new string(' ', indent)}{node.GetType().Name} '{node.Name}' '{node.Function}' [{arguments}] {node.Color.ToString("R", CultureInfo.InvariantCulture)} {node.ScreenPosition.ToString("R", CultureInfo.InvariantCulture)} locked {node.Locked}");

            if (node is TriggerNodeCondition { Else: { } elseNode })
                AppendNode(text, elseNode, indent + 2);
        }
    }
}
