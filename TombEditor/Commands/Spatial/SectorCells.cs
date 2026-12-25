#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Spatial;

/// <summary>Finds the sectors that the arguments of a query name.</summary>
internal static class SectorCells
{
    /// <summary>Gets the open sector at an address.</summary>
    /// <param name="space">The space with the versions of the rooms that the query reads.</param>
    /// <param name="address">The address.</param>
    /// <param name="reader">What reads the level, for the message, for example <c>The spatial queries read</c>.</param>
    /// <returns>The sector, or the one behind it when it is a wall portal.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The room is not there, or the sector is outside it or a wall.</exception>
    public static RoomCell Get(LevelSpace space, SectorAddress address, string reader)
    {
        Room room = RoomLookup.GetIn(space, address.Room, reader);

        RoomSectors.EnsureInside(address.Room, room, address.X, address.Z);

        return space.CellOf(room, address.X, address.Z)
            ?? throw new CommandInvalidArgumentsException($"The sector ({address.X}, {address.Z}) of room {address.Room} is a wall. Pass an open sector; sectors.get tells the walls.");
    }

    /// <summary>Gets the space in which every flip room among some addresses is there: the flip maps of their groups are on, all others off.</summary>
    /// <param name="level">The level.</param>
    /// <param name="addresses">The addresses.</param>
    /// <returns>The space.</returns>
    /// <exception cref="CommandInvalidArgumentsException">A room does not exist.</exception>
    public static LevelSpace SpaceOf(Level level, params SectorAddress[] addresses)
    {
        var flipMapsOn = new HashSet<int>();

        foreach (SectorAddress address in addresses)
        {
            if (RoomLookup.Get(level, address.Room) is { AlternateBaseRoom: not null } flipped)
                flipMapsOn.Add(flipped.AlternateGroup);
        }

        return new LevelSpace(level, flipMapsOn);
    }
}
