#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
        services.TryAddScoped<AdjoiningRooms>();
        services.TryAddScoped<FlipRooms>();
        services.TryAddScoped<LockedRooms>();
        services.TryAddScoped<MatchingRooms>();
        services.TryAddScoped<NewRooms>();
        services.TryAddScoped<RoomCropping>();
        services.TryAddScoped<RoomDeletion>();
        services.TryAddScoped<RoomMerging>();
        services.TryAddScoped<RoomMoves>();
        services.TryAddScoped<RoomNames>();
        services.TryAddScoped<RoomPortals>();
        services.TryAddScoped<RoomPropertyCopy>();
        services.TryAddScoped<RoomRebuild>();
        services.TryAddScoped<RoomSplitting>();
        services.TryAddScoped<AddedFaceRemoval>();
        services.TryAddScoped<RoomTransforms>();

        return services;
    }
}
