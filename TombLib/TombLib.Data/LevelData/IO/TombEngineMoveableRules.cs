#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.IO;

/// <summary>What TombEngine needs to be different in a moveable of an older game.</summary>
public static class TombEngineMoveableRules
{
    /// <summary>
    /// Changes a moveable of an older game to what TombEngine expects in the slot that the catalog names for it. One that has no such slot stays as it is.
    /// </summary>
    /// <param name="moveable">The moveable, which is changed itself. It still has the slot of the old game.</param>
    /// <param name="sourceVersion">The game that the moveable comes from.</param>
    /// <param name="refWad">The wad of TombEngine that has the skeleton for the holsters.</param>
    /// <param name="progressReporter">Is told what was changed.</param>
    /// <returns>The same moveable.</returns>
    public static WadMoveable ConvertMoveable(this WadMoveable moveable, TRVersion.Game sourceVersion, Wad2 refWad, IProgressReporter? progressReporter = null)
    {
        if (sourceVersion == TRVersion.Game.TombEngine)
            return moveable;

        var compatibleSlots = TrCatalog.GetMoveableTombEngineSlots(sourceVersion, moveable.Id.TypeId);

        if (compatibleSlots.Count == 0)
            return moveable;

        string newSlotName = TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, compatibleSlots[0]);

        void Report(string change)
            => progressReporter?.ReportInfo("    " + change + newSlotName);

        switch (newSlotName)
        {
            case "SHOTGUN_ANIM":
            case "CROSSBOW_ANIM":
            case "HK_ANIM":
            case "HARPOON_ANIM":
            case "GRENADE_ANIM":
            case "ROCKET_ANIM":
                MoveBackWeapon(moveable, Report);
                break;

            case "LARA_HOLSTERS":
            case "LARA_HOLSTERS_PISTOLS":
            case "LARA_HOLSTERS_UZIS":
            case "LARA_HOLSTERS_REVOLVER":
                PutHolstersOnLara(moveable, refWad, Report);
                break;

            case "HAIR_PRIMARY":
                if (sourceVersion.Native() > TRVersion.Game.TR3)
                    ConnectHair(moveable, Report);

                break;

            case "EXPANDING_PLATFORM":
                MovePivotOfPlatform(moveable, Report);
                break;

            case "LASERHEAD":
                if (sourceVersion == TRVersion.Game.TR5)
                    ShrinkLaserHead(moveable, Report);

                break;
        }

        WriteCollisionOfOldEngine(moveable, EngineSpec.OfOrUnknown(sourceVersion).Wads, Report);

        if (newSlotName.Contains("SWITCH_TYPE"))
            PutSwitchStatesInOrder(moveable, Report);

        if (newSlotName == "TWOBLOCK_PLATFORM" ||
            newSlotName.Contains("FALLING_BLOCK") ||
            newSlotName.Contains("TRAPDOOR"))
        {
            LowerBridge(moveable, Report);
        }

        if (newSlotName.Contains("BRIDGE") ||
            newSlotName.Contains("TRAPDOOR") ||
            newSlotName.Contains("RAISING_BLOCK") ||
            newSlotName.Contains("TWOBLOCK_PLATFORM") ||
            (newSlotName.Contains("PUSHABLE") && sourceVersion.Native() <= TRVersion.Game.TR3))
        {
            FitBridgeToSectors(moveable, Report);
        }

        RenumberSounds(moveable, sound => TrCatalog.GetTombEngineSound(sourceVersion, sound));

        if (HasFootprints(sourceVersion))
        {
            foreach (WadAnimCommand command in CommandsOf(moveable))
                FootstepCommands.ConvertToTombEngine(command);
        }

        return moveable;
    }

    /// <summary>
    /// Gives the animation commands of a moveable of TombEngine the sounds and the footprints of an older game. The meshes and the skeleton stay as they are.
    /// </summary>
    /// <param name="moveable">The moveable, which is changed itself.</param>
    /// <param name="targetVersion">The older game that the moveable goes to.</param>
    /// <returns>The same moveable.</returns>
    public static WadMoveable ConvertCommandsFromTombEngine(this WadMoveable moveable, TRVersion.Game targetVersion)
    {
        RenumberSounds(moveable, sound => TrCatalog.GetSoundOfTombEngine(targetVersion, sound));

        if (HasFootprints(targetVersion))
        {
            foreach (WadAnimCommand command in CommandsOf(moveable))
                FootstepCommands.ConvertFromTombEngine(command);
        }

        return moveable;
    }

    private static bool HasFootprints(TRVersion.Game version)
        => version.Native() is TRVersion.Game.TR3 or TRVersion.Game.TR4 or TRVersion.Game.TR5;

    private static IEnumerable<WadAnimCommand> CommandsOf(WadMoveable moveable)
        => moveable.Animations.SelectMany(static animation => animation.AnimCommands);

    // The old games keep a weapon on Lara's back in mesh 14, TombEngine in mesh 7.
    private static void MoveBackWeapon(WadMoveable moveable, Action<string> report)
    {
        if (moveable.Bones.Count < 15)
            return;

        report("Swapping back holster mesh #14 to mesh #7 for ");

        WadMesh weapon = moveable.Bones[14].Mesh.Clone();
        WadMesh other = moveable.Bones[7].Mesh.Clone();

        ChangeVertices(weapon, static position => position with { Y = position.Y + 200.0f, Z = position.Z - 20.0f });
        weapon.BoundingBox = weapon.CalculateBoundingBox();

        moveable.Bones[7].Mesh = weapon;
        moveable.Bones[14].Mesh = other;
    }

    // The holsters need the skeleton of Lara, with the two holsters on bones 1 and 4.
    private static void PutHolstersOnLara(WadMoveable moveable, Wad2 refWad, Action<string> report)
    {
        if (moveable.Bones.Count <= 8 || !refWad.Moveables.TryGetValue(WadMoveableId.Lara, out WadMoveable? lara))
            return;

        report("Copying holsters meshes for ");

        var bones = lara.Bones.ConvertAll(static bone => bone.Clone());
        bones[1].Mesh = moveable.Bones[4].Mesh.Clone();
        bones[4].Mesh = moveable.Bones[8].Mesh.Clone();

        moveable.Bones.Clear();
        moveable.Bones.AddRange(bones);
    }

    // The meshes of custom hair often have gaps between them: vertices 4 to 7 of a mesh belong at the places of vertices 0 to 3 of the next one.
    private static void ConnectHair(WadMoveable moveable, Action<string> report)
    {
        if (moveable.Bones.Count < 2)
            return;

        report("Adjusting mesh connections for ");

        for (int i = 0; i < moveable.Bones.Count - 1; i++)
        {
            WadMesh mesh = moveable.Bones[i].Mesh;
            WadBone nextBone = moveable.Bones[i + 1];

            if (mesh.VertexPositions.Count < 8 || nextBone.Mesh.VertexPositions.Count < 4)
                return;

            for (int j = 0; j < 4; j++)
                mesh.VertexPositions[j + 4] = nextBone.Mesh.VertexPositions[j] + nextBone.Translation;
        }
    }

    private static void MovePivotOfPlatform(WadMoveable moveable, Action<string> report)
    {
        report("Adjusting mesh and pivot point for ");

        foreach (WadBone bone in moveable.Bones)
        {
            // Bones can share a mesh.
            WadMesh mesh = bone.Mesh.Clone();
            ChangeVertices(mesh, MovePivot);
            bone.Mesh = mesh;
        }

        ChangeBoxes(moveable.Animations.SelectMany(static animation => animation.KeyFrames), static box => new BoundingBox(MovePivot(box.Minimum), MovePivot(box.Maximum)));

        static Vector3 MovePivot(Vector3 position)
            => position with { Z = position.Z + 512.0f };
    }

    // TR5 has the size of this sphere in its code.
    private static void ShrinkLaserHead(WadMoveable moveable, Action<string> report)
    {
        report("Removing collision for ");

        if (moveable.Bones.Count > 0)
            moveable.Bones[0].Mesh.BoundingSphere = new BoundingSphere(new Vector3(0.0f, 100.0f, -70.0f), 340.0f);
    }

    // TombEngine goes by the boxes of the key frames, where an old engine has some of them in its code.
    private static void WriteCollisionOfOldEngine(WadMoveable moveable, WadRules oldEngine, Action<string> report)
    {
        var keyFrames = moveable.Animations.SelectMany(static animation => animation.KeyFrames);

        if (oldEngine.SlotsWithoutCollision.Contains(moveable.Id.TypeId))
        {
            report("Removing collision for ");
            ChangeBoxes(keyFrames, static _ => new BoundingBox());
        }
        else if (oldEngine.SlotsWithFixedWidth.Contains(moveable.Id.TypeId))
        {
            report("Modifying collision for ");
            ChangeBoxes(keyFrames, static box => new BoundingBox(new Vector3(-256.0f, box.Minimum.Y, -256.0f), new Vector3(256.0f, box.Maximum.Y, 256.0f)));
        }
    }

    // In some wads the first resting animation of a switch has state 0, where TombEngine expects state 1.
    private static void PutSwitchStatesInOrder(WadMoveable moveable, Action<string> report)
    {
        if (moveable.Animations.Find(static animation => animation.KeyFrames.Count == 1) is not { StateId: 0 })
            return;

        report("Fixing switch state ID order for ");

        foreach (WadAnimation animation in moveable.Animations)
        {
            if (animation.StateId > 1 || animation.KeyFrames.Count != 1)
                continue;

            var newStateId = (ushort)(1 - animation.StateId);

            foreach (WadStateChange change in animation.StateChanges)
            {
                if (change.StateId == newStateId)
                    change.StateId = animation.StateId;
            }

            animation.StateId = newStateId;
        }
    }

    private static void LowerBridge(WadMoveable moveable, Action<string> report)
    {
        report("Adjusting bridge object collision box ");

        if (moveable.Animations.Count > 0)
            ChangeBoxes(moveable.Animations[0].KeyFrames, static box => new BoundingBox(box.Minimum, box.Maximum with { Y = box.Maximum.Y * 0.8f }));
    }

    // A bridge that is a little narrower than its sectors would leave gaps.
    private static void FitBridgeToSectors(WadMoveable moveable, Action<string> report)
    {
        report("Adjusting bridge bounds for ");

        if (moveable.Animations.Count > 0)
            ChangeBoxes(moveable.Animations[0].KeyFrames, static box => new BoundingBox(Fit(box.Minimum), Fit(box.Maximum)));

        static Vector3 Fit(Vector3 corner)
            => new(ToPowerOf2(corner.X), corner.Y, ToPowerOf2(corner.Z));

        static float ToPowerOf2(float value)
            => Math.Sign(value) * MathC.NearestPowerOf2((int)Math.Abs(value));
    }

    private static void RenumberSounds(WadMoveable moveable, Func<uint, uint> findSound)
    {
        foreach (WadAnimCommand command in CommandsOf(moveable))
        {
            if (command.Type != WadAnimCommandType.PlaySound)
                continue;

            try
            {
                command.ConvertLegacyConditions();
                command.Parameter2 = (short)findSound((uint)command.Parameter2);
            }
            catch (Exception)
            {
                // The catalog does not know the sound, so it keeps its number.
            }
        }
    }

    private static void ChangeVertices(WadMesh mesh, Func<Vector3, Vector3> change)
    {
        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexPositions[i] = change(mesh.VertexPositions[i]);
    }

    private static void ChangeBoxes(IEnumerable<WadKeyFrame> keyFrames, Func<BoundingBox, BoundingBox> change)
    {
        foreach (WadKeyFrame keyFrame in keyFrames)
            keyFrame.BoundingBox = change(keyFrame.BoundingBox);
    }
}
