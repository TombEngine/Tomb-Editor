#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Viewport;

namespace TombEditor.Composition;

/// <summary>
/// The services of the program that hold the state which moved out of <see cref="Editor"/>, and the ones that carry its requests and its events to the views: the editor forwards its members
/// to them, and the subscribers of its events hear their messages. The program passes the ones of its container, so the editor and every other part of the program share them.
/// </summary>
/// <param name="Sessions">The level session host, which holds the level and the state of the level.</param>
/// <param name="Opener">The opener of levels, which makes a level the open one.</param>
/// <param name="Messenger">The messenger, which carries the changes of that state.</param>
/// <param name="Notifications">The notifications, which post the messages for the user.</param>
/// <param name="Modes">The mode service, which holds the mode, the tool, the action and the highlighted split.</param>
/// <param name="Viewport">The state of the 3D view: the fly mode, the camera preview and the hidden selection.</param>
/// <param name="Coloring">The coloring of the sectors that the views draw.</param>
/// <param name="Camera">The requests to the camera of the 3D view.</param>
/// <param name="Shell">The requests to the main window.</param>
/// <param name="SettingsAnnouncer">The announcer of applied settings.</param>
public sealed record EditorServices(
    ILevelSessionHost Sessions,
    ILevelOpener Opener,
    IMessenger Messenger,
    INotificationService Notifications,
    IModeService Modes,
    IViewportService Viewport,
    ISectorColoring Coloring,
    ICameraRequests Camera,
    IShellCommands Shell,
    ISettingsAnnouncer SettingsAnnouncer)
{
    /// <summary>Gets the messages for the views, which run on the UI thread of the editor.</summary>
    internal ViewMessages Messages { get; private init; } = null!;

    /// <summary>
    /// Gets the services of a container.
    /// </summary>
    /// <param name="provider">The container, with the registrations of <c>AddTombEditor</c> (or of the parts of it that these services need).</param>
    /// <returns>The services.</returns>
    public static EditorServices From(IServiceProvider provider) => new(
        provider.GetRequiredService<ILevelSessionHost>(),
        provider.GetRequiredService<ILevelOpener>(),
        provider.GetRequiredService<IMessenger>(),
        provider.GetRequiredService<INotificationService>(),
        provider.GetRequiredService<IModeService>(),
        provider.GetRequiredService<IViewportService>(),
        provider.GetRequiredService<ISectorColoring>(),
        provider.GetRequiredService<ICameraRequests>(),
        provider.GetRequiredService<IShellCommands>(),
        provider.GetRequiredService<ISettingsAnnouncer>())
    {
        Messages = provider.GetRequiredService<ViewMessages>()
    };
}
