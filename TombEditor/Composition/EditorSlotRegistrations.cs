#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;

namespace TombEditor.Composition;

/// <summary>
/// Registers the classes of a level session that still take the editor by constructor.
/// </summary>
internal static class EditorSlotRegistrations
{
    /// <summary>Registers a class, one per level session, that is made with the editor of the session (<see cref="EditorSlot"/>).</summary>
    /// <typeparam name="T">The class.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="create">Makes the class. It returns nothing that lives longer than the session, as the scope of the session disposes what it returns.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddScopedWithEditor<T>(this IServiceCollection services, Func<Editor, T> create) where T : class
    {
        services.TryAddScoped<EditorSlot>();
        services.TryAddScoped(provider => create(provider.GetRequiredService<EditorSlot>().Editor));

        return services;
    }
}
