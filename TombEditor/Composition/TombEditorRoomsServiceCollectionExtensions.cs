#nullable enable

using Microsoft.Extensions.DependencyInjection;
using TombEditor.Rooms;

namespace TombEditor.Composition;

/// <summary>
/// The rooms slice of the composition root.
/// </summary>
public static class TombEditorRoomsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the edits of rooms: making, deleting, splitting, merging, cropping, moving, turning, naming and locking them, their flip rooms and their portals, and the rebuild of their geometry, each one per level session.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session that <c>AddTombEditorState</c> adds.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorRooms(this IServiceCollection services)
    {
        return services
            .AddScopedWithEditor(static editor => new AdjoiningRooms(editor))
            .AddScopedWithEditor(static editor => new FlipRooms(editor))
            .AddScopedWithEditor(static editor => new LockedRooms(editor))
            .AddScopedWithEditor(static editor => new MatchingRooms(editor))
            .AddScopedWithEditor(static editor => new NewRooms(editor))
            .AddScopedWithEditor(static editor => new RoomCropping(editor))
            .AddScopedWithEditor(static editor => new RoomDeletion(editor))
            .AddScopedWithEditor(static editor => new RoomMerging(editor))
            .AddScopedWithEditor(static editor => new RoomMoves(editor))
            .AddScopedWithEditor(static editor => new RoomNames(editor))
            .AddScopedWithEditor(static editor => new RoomPortals(editor))
            .AddScopedWithEditor(static editor => new RoomRebuild(editor))
            .AddScopedWithEditor(static editor => new RoomSplitting(editor))
            .AddScopedWithEditor(static editor => new RoomTransforms(editor));
    }
}
