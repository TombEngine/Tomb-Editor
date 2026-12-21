using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace TombLib.Workbench.AgentBridge.Instances;

/// <summary>
/// The two tools that the relay of a tool serves itself, beside the tools of the bridge it is connected to: <see cref="ListName"/> lists the running tools of the suite and
/// <see cref="SelectName"/> connects the relay to one instance of its tool. Also the texts that tell an agent about them.
/// </summary>
internal static class AgentInstanceRelayTools
{
    /// <summary>The name of the tool that lists the running instances.</summary>
    public const string ListName = "list_instances";

    /// <summary>The name of the tool that connects the relay to one instance.</summary>
    public const string SelectName = "select_instance";

    /// <summary>The name of the argument of <see cref="SelectName"/>.</summary>
    public const string InstanceArgument = "instance";

    /// <summary>Tells whether a tool name is one of the relay's own.</summary>
    /// <param name="name">The name of the tool that the agent called.</param>
    /// <returns><see langword="true"/> for <see cref="ListName"/> and <see cref="SelectName"/>.</returns>
    public static bool IsOwn(string? name)
        => name is ListName or SelectName;

    /// <summary>Writes the text that the relay adds to the instructions of the server.</summary>
    /// <param name="tool">The tool of the relay.</param>
    /// <returns>The text.</returns>
    public static string Instructions(AgentTool tool)
        => $"Several windows of {tool.DisplayName} can run at once, each with an agent bridge of its own, and this server talks to one of them. {ListName} lists the running tools "
            + $"of the suite (the tool, the file or project open in it, its process id) and {SelectName} connects this server to one {tool.DisplayName} by its instance id. When "
            + $"exactly one {tool.DisplayName} runs, this server connects to it by itself; when that happens after this handshake, the instructions of that window come with the "
            + $"answer of your next tool call. After {SelectName}, read the commands again: they are those of the window you selected, "
            + "and what the user allowed in another window does not carry over. When the selected window closes or turns its bridge off, the calls fail until you select an "
            + "instance again.";

    /// <summary>Writes the definitions of the two tools, as the answer of <c>tools/list</c> lists them.</summary>
    /// <param name="tool">The tool of the relay.</param>
    /// <returns>The definitions.</returns>
    public static IReadOnlyList<JsonObject> Definitions(AgentTool tool)
    {
        string name = tool.DisplayName;

        var list = new JsonObject
        {
            ["name"] = ListName,
            ["title"] = "List the running tools",
            ["description"] =
                "Lists the tools of the suite (Tomb Editor, WadTool, SoundTool, TombIDE) that run now with their agent bridge on, so you can tell two windows of a tool apart. "
                + "The answer is JSON: \"server\" is the id of the tool this server reaches; \"selected\" is the instance id this server is connected to, or null; \"instances\" "
                + "lists each running instance, oldest first per tool, with \"instance\" (the id to give " + SelectName + "), \"tool\" (the id of the tool, which is also the name "
                + "of its MCP server in the setup that the suite writes), \"toolName\", \"processId\" (the id of its process; one TombIDE process runs one tombide instance per "
                + "open project and one tombide-projects instance), \"document\" (the full path of the file open in it, or the folder of its project, or null when it has none), "
                + "\"selectable\" (true when this server can connect to it: it is an instance of " + name + ") and \"selected\".",
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject(),
                ["additionalProperties"] = false
            },
            ["annotations"] = new JsonObject { ["readOnlyHint"] = true }
        };

        var select = new JsonObject
        {
            ["name"] = SelectName,
            ["title"] = "Work in one " + name,
            ["description"] =
                "Connects this server to one running " + name + ", by its instance id from " + ListName + ". The commands you see after it are those of that window, so list them "
                + "again; the window you were connected to before is left as it is, and what its user allowed does not carry over. The answer is JSON: \"instance\", \"toolName\", "
                + "\"processId\" and \"document\" of the selected instance, as " + ListName + " gives them, and \"instructions\", the instructions of that window when they differ "
                + "from those you received when you connected, or null.",
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    [InstanceArgument] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "The instance id from " + ListName + ", for example \"" + tool.Id + ".k3x9q2\"."
                    }
                },
                ["required"] = new JsonArray(InstanceArgument),
                ["additionalProperties"] = false
            }
        };

        return [list, select];
    }

    /// <summary>Writes the answer of <see cref="ListName"/>.</summary>
    /// <param name="tool">The tool of the relay.</param>
    /// <param name="instances">The running instances of the suite.</param>
    /// <param name="selected">The bridge name of the instance the relay is connected to, or <see langword="null"/>.</param>
    /// <returns>The answer.</returns>
    public static JsonObject ListAnswer(AgentTool tool, IReadOnlyList<AgentInstance> instances, string? selected)
    {
        var items = new JsonArray();

        foreach (AgentInstance instance in instances.OrderBy(instance => OrderOf(instance.ToolId)))
        {
            JsonObject item = Describe(instance);

            item["selectable"] = instance.ToolId == tool.Id;
            item["selected"] = instance.Bridge == selected;
            items.Add(item);
        }

        return new JsonObject
        {
            ["server"] = tool.Id,
            ["selected"] = selected,
            ["instances"] = items
        };
    }

    /// <summary>Describes one instance with the fields that both answers share.</summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The fields <c>instance</c>, <c>tool</c>, <c>toolName</c>, <c>processId</c> and <c>document</c>.</returns>
    public static JsonObject Describe(AgentInstance instance)
        => new()
        {
            ["instance"] = instance.Bridge,
            ["tool"] = instance.ToolId,
            ["toolName"] = DisplayNameOf(instance.ToolId),
            ["processId"] = instance.ProcessId,
            ["document"] = instance.Document
        };

    /// <summary>Gets the name of a tool for the user, or its id for a tool this version does not know.</summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <returns>The name.</returns>
    public static string DisplayNameOf(string toolId)
        => AgentTools.All.FirstOrDefault(tool => tool.Id == toolId)?.DisplayName ?? toolId;

    // The tools in the order of the AI agents page; a tool this version does not know comes last. The sort is stable, so each tool keeps the order of the list.
    private static int OrderOf(string toolId)
    {
        for (int i = 0; i < AgentTools.All.Count; i++)
        {
            if (AgentTools.All[i].Id == toolId)
                return i;
        }

        return AgentTools.All.Count;
    }
}
