#nullable enable

using System;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands that change the properties of rooms (see <see cref="RoomServices"/>).
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
public sealed class RoomPropertyServices(LevelSession session, EditorUndoManager history, ILevelDocument document)
{
    /// <summary>Toggles a flag of a room. A flag that the engine does not have can be taken off, for a room that has it from another engine, but not set.</summary>
    /// <param name="room">The room.</param>
    /// <param name="flag">The flag.</param>
    /// <exception cref="CommandRefusedException">The game version does not have the flag.</exception>
    public void ToggleFlag(Room room, RoomFlag flag)
    {
        RoomProperties properties = room.Properties;
        RoomRules rules = session.Level.Settings.Engine.Rooms;

        (bool isPossible, string feature, Action toggle) = flag switch
        {
            RoomFlag.Outside => (rules.HasSkyAndOutside || properties.FlagOutside, "Outside flag", () => properties.FlagOutside = !properties.FlagOutside),
            RoomFlag.Skybox => (rules.HasSkyAndOutside || properties.FlagHorizon, "Skybox flag", () => properties.FlagHorizon = !properties.FlagHorizon),
            RoomFlag.NoLensflare => (rules.HasLensFlareSwitch || properties.FlagNoLensflare, "NL flag", () => properties.FlagNoLensflare = !properties.FlagNoLensflare),
            RoomFlag.NoPathfinding => (true, string.Empty, () => properties.FlagExcludeFromPathFinding = !properties.FlagExcludeFromPathFinding),
            RoomFlag.Cold => (rules.HasCold || properties.FlagCold, "Cold flag", () => properties.FlagCold = !properties.FlagCold),
            RoomFlag.NoCaustics => (rules.HasCausticsSwitch || properties.FlagNoCaustics, "No caustics", () => properties.FlagNoCaustics = !properties.FlagNoCaustics),
            RoomFlag.Damage => (rules.HasDamage || properties.FlagDamage, "Damage flag", () => properties.FlagDamage = !properties.FlagDamage),
            RoomFlag.Locked => (true, string.Empty, () => properties.Locked = !properties.Locked),
            RoomFlag.Hidden => (true, string.Empty, (Action)(() => properties.Hidden = !properties.Hidden)),
            _ => throw new ArgumentOutOfRangeException(nameof(flag), flag, null)
        };

        if (!isPossible)
            throw new CommandRefusedException(feature + " is not supported in current game version.", PopupType.Info);

        history.PushRoomPropertiesChanged(room);
        toggle();
        document.AnnounceRoomPropertiesChange(room);
    }
}
