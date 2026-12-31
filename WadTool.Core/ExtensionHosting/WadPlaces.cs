using System;
using TombLib.Wad;
using WadTool.Extensions;
using WadTool.Sessions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Turns the roles of the open wads into the places of the extensions, and back.
/// </summary>
internal static class WadPlaces
{
    /// <summary>Gets the place of a role.</summary>
    /// <param name="area">The role.</param>
    /// <returns>The place.</returns>
    public static WadPlace GetPlace(WadArea area)
        => area is WadArea.Source ? WadPlace.Source : WadPlace.Destination;

    /// <summary>Gets the role of a place.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The role.</returns>
    /// <exception cref="ArgumentException">The value is not a place.</exception>
    public static WadArea GetArea(WadPlace place)
        => place == WadPlace.Destination ? WadArea.Destination
            : place == WadPlace.Source ? WadArea.Source
            : throw new ArgumentException($"WadTool has no place \"{place.Id}\" for a wad.", nameof(place));
}
