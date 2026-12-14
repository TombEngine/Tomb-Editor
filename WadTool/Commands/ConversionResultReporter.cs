#nullable enable

using Nickelony.Toolkit.Commands;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using WadTool.Operations;

namespace WadTool.Commands;

/// <summary>
/// Shows what a conversion that the user started from a menu did, as the operations of the menus always said it in the popup of the main window (for example "3 meshes were
/// converted"). The commands of the conversions show nothing themselves, because an agent that runs them must never wait for the user; they return the count, which this class
/// turns into the message.
/// </summary>
/// <remarks>
/// <see cref="CommandHost.CommandRunCompleted"/> is the history of the runs of the menus, buttons and keys. The agent bridge runs through a runner of its own, so an agent run never
/// reaches this class and an agent never causes a popup.
/// </remarks>
public sealed class ConversionResultReporter
{
    private readonly WadToolClass _tool;

    /// <summary>Initializes a new instance of the <see cref="ConversionResultReporter"/> class and starts listening.</summary>
    /// <param name="host">The host whose runs are watched.</param>
    /// <param name="tool">The tool object, whose popup shows the message.</param>
    public ConversionResultReporter(CommandHost host, WadToolClass tool)
    {
        _tool = tool;

        host.CommandRunCompleted += HandleCommandRunCompleted;
    }

    private void HandleCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        if (e.Result.Outcome is not CommandRunOutcome.Completed || e.Result.ReadValue<ConversionResult>() is not { } result)
            return;

        string? message = e.Request.CommandId switch
        {
            WadToolCommandIds.LightingToVertexColors or WadToolCommandIds.LightingToNormals => ConversionMessages.Lighting(result.Changed),
            WadToolCommandIds.UvToTiled => ConversionMessages.UvMapping(result.Changed, uvMapped: false),
            WadToolCommandIds.UvToUvMapped => ConversionMessages.UvMapping(result.Changed, uvMapped: true),
            WadToolCommandIds.TexturesConsolidate => ConversionMessages.Consolidation(result.Changed),
            _ => null
        };

        if (message is not null)
            _tool.SendMessage(message, PopupType.Info);
    }
}
