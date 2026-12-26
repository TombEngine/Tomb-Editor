#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>
/// Turns a trigger parameter into the number that the trigger words of both compilers hold: the number of a room, of a moveable, AI object, camera,
/// sink or flyby camera in its table of the level file, the script id of a static (which gets one when it has none), or a plain number. Each compiler
/// puts the number into the trigger words of its own format.
/// </summary>
internal sealed class TriggerParameterEncoder
{
    /// <summary>Gets the game version of the level, which says which moveables are AI objects.</summary>
    public required TRVersion.Game GameVersion { get; init; }

    /// <summary>Gets the number of each room in the level file.</summary>
    public required IReadOnlyDictionary<Room, int> Rooms { get; init; }

    /// <summary>Gets the number of each moveable that the level file holds as an item.</summary>
    public required IReadOnlyDictionary<MoveableInstance, int> Moveables { get; init; }

    /// <summary>Gets the number of each moveable that the level file holds as an AI object.</summary>
    public required IReadOnlyDictionary<MoveableInstance, int> AiObjects { get; init; }

    /// <summary>Gets the numbers of the cameras, flyby cameras and sinks.</summary>
    public required CameraTables Cameras { get; init; }

    /// <summary>Gets the script ids of the level, to which a static without one is added.</summary>
    public required ScriptIdTable<IHasScriptID> ScriptIds { get; init; }

    /// <summary>Gets the reporter that takes the warnings.</summary>
    public required IProgressReporter Reporter { get; init; }

    /// <summary>
    /// Gets the number for a parameter of a trigger, or 0 with a warning when the parameter names an object the level file does not hold, an object
    /// that cannot be triggered, or a number above <paramref name="upperBound"/>. A plain number is cut to the bits of the bound.
    /// </summary>
    /// <param name="parameter">The target, timer, extra or plugin of the trigger, or <see langword="null"/> for 0.</param>
    /// <param name="trigger">The trigger, named in the warnings.</param>
    /// <param name="upperBound">The largest number the trigger word has room for.</param>
    /// <exception cref="Exception">The parameter is of a kind that the compilers do not know.</exception>
    public ushort Encode(ITriggerParameter? parameter, TriggerInstance trigger, ushort upperBound)
    {
        int index;

        switch (parameter)
        {
            case null:
                index = 0;
                break;

            case Room room:
                index = Rooms[room];
                break;

            case MoveableInstance moveable:
                index = MoveableIndex(moveable, trigger);
                break;

            case CameraInstance camera:
                index = Cameras.Cameras[camera];
                break;

            case SinkInstance sink:
                index = Cameras.Sinks[sink];
                break;

            case FlybyCameraInstance flybyCamera:
                index = Cameras.FlybyCameras[flybyCamera];
                break;

            case StaticInstance mesh:
                // A static that has no script id gets one for the level file.
                index = mesh.ScriptId is uint scriptId ? unchecked((int)scriptId) : unchecked((int)ScriptIds.UpdateWithNewId(mesh, null));
                break;

            case ObjectInstance other:
                Reporter.ReportWarn("Triggering an object of type " + other.GetType().Name + " is not supported ('" + trigger + "'). Game version mismatch?");
                return 0;

            case TriggerParameterUshort number:
                index = number.Key & upperBound;
                break;

            default:
                throw new Exception("Trigger has unrecognized parameter! ('" + trigger + "')");
        }

        if (index > upperBound)
        {
            Reporter.ReportWarn("Trigger parameter is too big ('" + trigger + "'). Game version mismatch?");
            return 0;
        }

        return (ushort)index;
    }

    // The number of a moveable in the table of AI objects or of items, by what the catalog of the game version says it is; 0 with a warning when the
    // level file does not hold it (its wad object is missing, or the game version keeps AI objects with the items).
    private int MoveableIndex(MoveableInstance moveable, TriggerInstance trigger)
    {
        bool isAI = TrCatalog.IsMoveableAI(GameVersion, moveable.WadObjectId.TypeId);
        IReadOnlyDictionary<MoveableInstance, int> table = isAI ? AiObjects : Moveables;

        if (table.TryGetValue(moveable, out int index))
            return index;

        Reporter.ReportWarn("Trigger '" + trigger + "') referring to illegal moveable '" + moveable + "'.");
        return 0;
    }
}
