#nullable enable

using System.Linq;
using System.Numerics;
using System.Threading;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.IO;

/// <summary>Changes the objects in the rooms of a TR4 project to what they have to be in TombEngine.</summary>
/// <param name="level">The level, which has its new wads already.</param>
/// <param name="slots">The slots that the moveables of the wads got.</param>
/// <param name="progressReporter">Is told of objects that no wad has.</param>
/// <param name="cancelToken">Stops the conversion.</param>
internal sealed class TombEngineObjectConversion(Level level, TombEngineSlotMap slots, IProgressReporter progressReporter, CancellationToken cancelToken)
{
    // Bits for the way the spikes move; TombEngine has the numbers 1 and 2 for them.
    private const int SpikeFirstModeFlag = 16;
    private const int SpikeSecondModeFlag = 32;

    /// <summary>Changes the objects of all rooms.</summary>
    public void Convert()
    {
        foreach (Room room in level.ExistingRooms)
        {
            cancelToken.ThrowIfCancellationRequested();

            foreach (var instance in room.Objects)
            {
                switch (instance)
                {
                    case MoveableInstance moveable:
                        ConvertMoveable(moveable);
                        break;

                    case StaticInstance @static:
                        ConvertStatic(@static);
                        break;

                    case LightInstance { Type: LightType.FogBulb } fogBulb:
                        fogBulb.Intensity /= 5.0f;
                        break;
                }

                if (instance is IHasLuaName named)
                    named.AllocateNewLuaName();
            }
        }
    }

    private void ConvertMoveable(MoveableInstance moveable)
    {
        if (slots.TryFindMoveable(moveable.WadObjectId.TypeId, out uint newSlot))
            moveable.WadObjectId = new WadMoveableId(newSlot);
        else
            progressReporter.ReportWarn("Slot not found! " + moveable.WadObjectId.TypeId);

        // TR4 does not tint what is lit by lights.
        if (level.Settings.WadTryGetMoveable(moveable.WadObjectId) is { } model && model.Meshes.Any(static mesh => mesh.LightingType == WadMeshLightingType.Normals))
            moveable.Color = Vector3.One;

        if (TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, moveable.WadObjectId.TypeId).Contains("TEETH_SPIKES"))
            TurnSpikes(moveable);
    }

    private void ConvertStatic(StaticInstance @static)
    {
        if (level.Settings.WadTryGetStatic(@static.WadObjectId) is { } model && model.Mesh.LightingType == WadMeshLightingType.Normals)
            @static.Color = Vector3.One;
    }

    // TombEngine turns spikes as any object, where TR4 reads the direction from the OCB.
    private static void TurnSpikes(MoveableInstance spikes)
    {
        TeethSpikes placement = TeethSpikes.FromOcb(spikes.Ocb);

        spikes.RotationY = 0.0f;

        if (placement.TurnsAboutX)
            spikes.RotationX = placement.Angle;
        else
            spikes.Roll = -placement.Angle;

        spikes.Position += placement.Offset;

        if ((spikes.Ocb & SpikeFirstModeFlag) != 0)
            spikes.Ocb = 1;
        else if ((spikes.Ocb & SpikeSecondModeFlag) != 0)
            spikes.Ocb = 2;
        else
            spikes.Ocb = 0;
    }
}
