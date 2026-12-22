using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombLib.Workbench.DependencyInjection;
using WadTool.Documents;
using WadTool.Selection;
using WadTool.Sessions;

namespace WadTool.Composition;

/// <summary>
/// Registers the parts of WadTool that need no user interface: the messenger, the workspace with the session of each open wad, and the session of each open editor.
/// </summary>
/// <remarks>
/// Every registration uses TryAdd, so a caller (a test) can register its own first. The state of a wad is scoped: it is resolved from <see cref="WadSession.Services"/>, never from the
/// root, so build the provider with scope validation in debug builds and tests.
/// </remarks>
public static class WadToolCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers the messenger of WadTool: one strong-reference messenger for the whole run, through which the services announce what changed. Nobody uses the static default of the
    /// toolkit. A recipient registers in its constructor and unregisters when it ends, because a strong messenger keeps it alive until then.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddWadToolMessenger(this IServiceCollection services)
    {
        services.TryAddSingleton<IMessenger>(static _ => new StrongReferenceMessenger());

        return services;
    }

    /// <summary>
    /// Registers the workspace (one for the program), the session of an open wad (one per wad), which the services of the session take for their wad, and the state of each wad that
    /// lives with its session: its document state and the selection of its tree.
    /// </summary>
    /// <param name="services">The service collection, with the messenger of <see cref="AddWadToolMessenger"/>.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddWadSessionServices(this IServiceCollection services)
    {
        services.TryAddSingleton<IWadWorkspace, WadWorkspace>();
        services.AddSessionSlot<WadSession>();
        services.TryAddScoped<WadDocumentState>();
        services.TryAddScoped<WadTreeSelection>();

        return services;
    }

    /// <summary>
    /// Registers the editor sessions: the editors open on each wad (a service of the wad session), the session of an open editor (one per editor), which the services of the editor
    /// take, and the messenger of each editor, a keyed service of its session (<see cref="EditorSession.MessengerKey"/>) that no other editor and nothing of the program hears.
    /// </summary>
    /// <param name="services">The service collection, with the wad sessions of <see cref="AddWadSessionServices"/>.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>The editor messenger resolves the editor session first, so it throws in a scope of a wad session, in a scope of no session and in the root.</remarks>
    public static IServiceCollection AddEditorSessionServices(this IServiceCollection services)
    {
        services.AddSessionSlot<EditorSession>();
        services.TryAddScoped<WadEditorSessions>();
        services.TryAddKeyedScoped<IMessenger>(EditorSession.MessengerKey, static (provider, _) =>
        {
            _ = provider.GetRequiredService<EditorSession>();

            return new StrongReferenceMessenger();
        });

        return services;
    }
}
