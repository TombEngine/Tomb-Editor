using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Notifications;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells the extensions when a level was built.
/// </summary>
/// <param name="notifications">Shows the user what an extension failed with.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to call the handlers on the thread of the build.</param>
/// <param name="logger">Logs the handlers that failed.</param>
public sealed class LevelBuilds(INotificationService notifications, IUiDispatcher? dispatcher = null, ILogger<LevelBuilds>? logger = null) : ILevelBuilds
{
    /// <inheritdoc />
    public event Action<BuiltLevel>? Finished;

    /// <summary>
    /// Tells the extensions that a level was built, and waits for them. The build is good whatever they do, so one that fails is logged and named to the user, and the others are told.
    /// </summary>
    /// <param name="level">The level that was built.</param>
    public void AnnounceFinished(BuiltLevel level)
        => dispatcher.RunOnUiThread(() =>
        {
            foreach (Action<BuiltLevel> handler in Finished?.GetInvocationList().Cast<Action<BuiltLevel>>() ?? [])
                Call(handler, level);
        });

    private void Call(Action<BuiltLevel> handler, BuiltLevel level)
    {
        try
        {
            handler(level);
        }
        catch (Exception exception)
        {
            string extension = handler.Method.Module.Assembly.GetName().Name!;

            logger?.LogError(exception, "The extension {Extension} failed after a build.", extension);
            notifications.Notify($"The extension {extension} failed after the build: {exception.Message}", PopupType.Error, showWhileInactive: true);
        }
    }
}
