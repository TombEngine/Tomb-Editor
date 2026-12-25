#nullable enable

using Microsoft.Extensions.DependencyInjection;
using TombEditor.Triggers;

namespace TombEditor.Composition;

/// <summary>
/// The triggers slice of the composition root.
/// </summary>
public static class TombEditorTriggersServiceCollectionExtensions
{
    /// <summary>
    /// Registers the placing of triggers and the deletion of event sets, each one per level session.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session that <c>AddTombEditorState</c> adds.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorTriggers(this IServiceCollection services)
    {
        return services
            .AddScopedWithEditor(static editor => new EventSetDeletion(editor))
            .AddScopedWithEditor(static editor => new TriggerPlacing(editor));
    }
}
