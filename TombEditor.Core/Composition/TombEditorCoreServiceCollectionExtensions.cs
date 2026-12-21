using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using TombEditor.Notifications;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;

namespace TombEditor.Composition;

/// <summary>
/// Registers the parts of Tomb Editor that need no user interface: the messenger, the services of the whole program, and the level session with the state that belongs to it.
/// </summary>
/// <remarks>
/// Every registration uses TryAdd, so a caller (a test) can register its own first. The state of a level is scoped: it is resolved from <see cref="LevelSession.Services"/>, never from
/// the root, so build the provider with scope validation in debug builds and tests.
/// </remarks>
public static class TombEditorCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers the messenger of the editor: one strong-reference messenger for the whole run, through which the services announce what changed. Nobody uses the static default of
    /// the toolkit. A recipient registers in its constructor and unregisters when it ends, because a strong messenger keeps it alive until then.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorMessenger(this IServiceCollection services)
    {
        services.TryAddSingleton<IMessenger>(static _ => new StrongReferenceMessenger());

        return services;
    }

    /// <summary>
    /// Registers the notifications (one for the program): the messages for the user belong to no level, and the parts of the program that post them outlive a level or run before
    /// the first one.
    /// </summary>
    /// <param name="services">The service collection, with the messenger of <see cref="AddTombEditorMessenger"/>.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorNotifications(this IServiceCollection services)
    {
        services.TryAddSingleton<INotificationService, NotificationService>();

        return services;
    }

    /// <summary>
    /// Registers the level session host (one for the program) and the services that hold the state of one level (one per session): the session itself, which the services of the
    /// session take for its level, the selection and the picks.
    /// </summary>
    /// <param name="services">The service collection, with the messenger of <see cref="AddTombEditorMessenger"/>.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddLevelSessionServices(this IServiceCollection services)
    {
        services.TryAddSingleton<ILevelSessionHost, LevelSessionHost>();
        services.TryAddScoped<LevelSessionSlot>();
        services.TryAddScoped(static provider => provider.GetRequiredService<LevelSessionSlot>().Session
            ?? throw new InvalidOperationException("The scope belongs to no level session: the services of a level are resolved from LevelSession.Services."));
        services.TryAddScoped<ISelectionService, SelectionService>();
        services.TryAddScoped<IPickService, PickService>();

        return services;
    }
}
