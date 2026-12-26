#nullable enable

namespace TombEditor.Commands.Lights;

/// <summary>
/// The ids of the cores of the Lights command group: the Actions that add, move and edit lights, set the ambient light and the sun of rooms, and relight rooms. The lights are read back with
/// <c>lights.list</c> and <c>objects.get</c>, and deleted with <c>objects.delete</c>.
/// </summary>
public static class LightsCommandIds
{
    /// <summary>Adds a light to a sector of a room (<see cref="AddLightArguments"/>, answering <see cref="LightResult"/>).</summary>
    public const string Add = "lights.add";

    /// <summary>Places a light at a position of its room (<see cref="MoveLightArguments"/>, answering <see cref="LightResult"/>).</summary>
    public const string Move = "lights.move";

    /// <summary>Changes the type and the settings of a light (<see cref="EditLightArguments"/>, answering <see cref="LightResult"/>).</summary>
    public const string Edit = "lights.edit";

    /// <summary>Sets the ambient light of rooms (<see cref="SetRoomAmbientArguments"/>, answering <see cref="RoomAmbientResult"/>).</summary>
    public const string SetRoomAmbient = "lights.set-room-ambient";

    /// <summary>Sets the sun light of rooms, adding one to a room that has none (<see cref="SetRoomSunArguments"/>, answering <see cref="RoomSunResult"/>).</summary>
    public const string SetRoomSun = "lights.set-room-sun";

    /// <summary>Computes the lighting of rooms now (<see cref="RelightArguments"/>, answering <see cref="RelightResult"/>).</summary>
    public const string Relight = "lights.relight";
}
