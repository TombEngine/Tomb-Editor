#nullable enable

namespace TombEditor.Commands.Lights;

/// <summary>
/// The cores of the Lights command group: what the commands <c>lights.*</c> run for an agent. Each one takes its rooms and lights by address, shows nothing and leaves the selection of the user alone.
/// </summary>
/// <remarks>
/// <para>
/// An edit pushes the undo instances of the editor (one step for a command run) and relights through the editor (<see cref="Editor.UpdateRoomLighting"/>), which bakes the lights at once in the
/// Lighting mode and marks the rooms otherwise; <see cref="Relight"/> bakes them whatever the mode.
/// </para>
/// <para>
/// A slot or an address that names nothing, a value out of its range and a setting that the type of the light does not use throw
/// <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>; a stale address and a type or a setting that the game version of the level does not have throw
/// <see cref="CommandRefusedException"/>. Nothing changes before a refusal.
/// </para>
/// </remarks>
public interface ILightServices
{
    /// <summary>Adds a light to a sector of a room.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new light.</returns>
    LightResult Add(AddLightArguments arguments);

    /// <summary>Places a light at a position of its room.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The light after the move.</returns>
    LightResult Move(MoveLightArguments arguments);

    /// <summary>Changes the type and the settings of a light.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The light after the change.</returns>
    LightResult Edit(EditLightArguments arguments);

    /// <summary>Sets the ambient light of rooms.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The ambient light of each room.</returns>
    RoomAmbientResult SetRoomAmbient(SetRoomAmbientArguments arguments);

    /// <summary>Sets the sun light of rooms, adding one to a room that has none.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The sun light of each room.</returns>
    RoomSunResult SetRoomSun(SetRoomSunArguments arguments);

    /// <summary>Bakes the lighting of rooms now, whatever the mode of the editor. It changes no level data and makes no undo step.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The rooms that were relit.</returns>
    RelightResult Relight(RelightArguments arguments);
}
