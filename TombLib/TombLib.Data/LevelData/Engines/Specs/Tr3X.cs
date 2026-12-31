#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.Lighting.Objects;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What TR3X can do: everything of Tomb Raider III, and the differences here.</summary>
internal static class Tr3X
{
    public static EngineSpec Spec { get; } = Tr3.Spec with
    {
        Version = TRVersion.Game.TR3X,
        Name = "TR3X",
        AgentGuide = "trx.md",
        OwnLimits = TrxLimits.OfTr3X,

        Rooms = Tr3.Spec.Rooms with
        {
            MaxFlipGroup = static _ => 9,
            FlipsAllRooms = static settings => !settings.TrxUseAlternateGroups,
            MaxFlipGroupInRoomPanel = 9,
            HasCold = true,
            HasDamage = true,
            Reverb = ReverbSupport.Played,
            HasVerticalPortalsToEveryRoom = true,
            MoreRoomVerticesNote = null,
            PlaysPipeAsLarge = true
        },

        Sectors = Tr3.Spec.Sectors with
        {
            HasSlidesInQuicksand = false
        },

        Lights = Tr3.Spec.Lights with
        {
            // TRX draws TR3 with the light of the PlayStation game at first, where an object gets half of the light of its room. In the other lighting models of its settings it gets all of it.
            // This is intended, so the view shows it.
            ObjectLighting = new Tr3ObjectLighting(shareOfRoomLight: 0.5f)
        },

        Fog = Tr3.Spec.Fog with
        {
            DistanceFormula = DistanceFogFormula.FadesByDistance,

            // What the options of the player start with.
            DefaultDistance = new(Vector3.Zero, 22.0f, 30.0f),
            Script = FogScript.TrxGameFlow,
            ScriptGame = 3
        },

        Cameras = Tr3.Spec.Cameras with
        {
            Modes = [CameraInstanceMode.Default, CameraInstanceMode.Locked],
            ModesInFile = new Dictionary<CameraInstanceMode, CameraInstanceMode>(),
            WritesGlideOut = true,
            HasFlybys = static settings => !settings.TrxConvertFlybysToCinematicFrames,
            FlybyStopCamera = FlybyStopCamera.Last
        },

        Textures = Tr3.Spec.Textures with
        {
            LastFootStepSound = TextureFootStep.Type.Custom2
        },

        Options = Tr3.Spec.Options with
        {
            Used =
            [
                .. Tr3.Spec.Options.Used,
                LevelOption.TrxTextureBitDepth,
                LevelOption.TrxConvertFlybysToCinematicFrames,
                LevelOption.TrxUseAlternateGroups
            ]
        },

        Objects = Tr3.Spec.Objects with
        {
            OpeningMoveables = OpeningSlots.OfTr3X,
            // The engine reads the color of the sprite and draws it without.
            RoomSpriteTint = RoomSpriteTint.None,
            HasLuaNames = true,
            HasLuaProperties = true
        },

        Triggers = Tr3.Spec.Triggers with
        {
            Types = [.. Tr3.Spec.Triggers.Types, TriggerType.HeavySwitch, TriggerType.HeavyAntitrigger, TriggerType.Monkey, TriggerType.Crawl, TriggerType.Climb],
            TargetTypes = [.. Tr3.Spec.Triggers.TargetTypes, TriggerTargetType.FlyByCamera]
        },

        Sounds = Tr3.Spec.Sounds with
        {
            HasMainSfx = false,
            HasGrowingMap = true
        }
    };
}
