#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Undo;

namespace TombEditor.Composition;

/// <summary>
/// The undo slice of the composition root: the undo history of each level session and the words that it shows the user.
/// </summary>
public static class TombEditorUndoServiceCollectionExtensions
{
    /// <summary>
    /// Registers the undo history of a level (<see cref="EditorUndoManager"/>, one per level session, so the history ends with its level) and the words of the history (<see cref="LegacyUndoTexts"/>, one for the program, so every
    /// history speaks the language of the user from its first step). The empty history of a level is announced when the level replaces another.
    /// The log of everything that changed the level and of its saves (<see cref="LevelChangeLog"/>, one per level session) follows the history and the level document.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger, the notifications, the level session services, the level document, the mode service and the requests to the main window of
    /// <c>TombEditor.Core</c>, and the settings.
    /// </param>
    /// <returns>The service collection.</returns>
    /// <remarks>Every registration uses TryAdd, so a caller (a test) can register its own first.</remarks>
    public static IServiceCollection AddTombEditorUndo(this IServiceCollection services)
    {
        services.TryAddSingleton<LegacyUndoTexts>();
        services.TryAddScoped<EditorUndoManager>();
        services.TryAddScoped<LevelChangeLog>();
        services.TryAddScoped<ILevelChangeLog>(static provider => provider.GetRequiredService<LevelChangeLog>());

        return services.AddLevelSessionHandover<UndoHistoryHandover>();
    }
}
