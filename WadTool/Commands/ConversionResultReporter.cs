#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using WadTool.Notifications;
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
    private readonly INotificationService _notifications;

    /// <summary>Initializes a new instance of the <see cref="ConversionResultReporter"/> class and starts listening.</summary>
    /// <param name="host">The host whose runs are watched.</param>
    /// <param name="notifications">The notifications of the main window, whose popup shows the message.</param>
    public ConversionResultReporter(CommandHost host, INotificationService notifications)
    {
        _notifications = notifications;

        host.CommandRunCompleted += HandleCommandRunCompleted;
    }

    private void HandleCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        if (MessageOf(e.Request.CommandId, e.Result) is { } message)
            _notifications.Notify(message, PopupType.Info);
    }

    /// <summary>Gets the message of a run of a conversion.</summary>
    /// <param name="commandId">The command that ran.</param>
    /// <param name="result">How the run ended.</param>
    /// <returns>The message, or <see langword="null"/> for a run that did not complete and for a command that is no conversion, whose value has another shape and is not read.</returns>
    internal static string? MessageOf(string commandId, CommandRunResult result)
    {
        Func<int, string>? message = commandId switch
        {
            WadToolCommandIds.LightingToVertexColors or WadToolCommandIds.LightingToNormals => ConversionMessages.Lighting,
            WadToolCommandIds.UvToTiled => static changed => ConversionMessages.UvMapping(changed, uvMapped: false),
            WadToolCommandIds.UvToUvMapped => static changed => ConversionMessages.UvMapping(changed, uvMapped: true),
            WadToolCommandIds.TexturesConsolidate => ConversionMessages.Consolidation,
            _ => null
        };

        return message is not null && result.Outcome is CommandRunOutcome.Completed && result.ReadValue<ConversionResult>() is { } conversion
            ? message(conversion.Changed)
            : null;
    }
}
