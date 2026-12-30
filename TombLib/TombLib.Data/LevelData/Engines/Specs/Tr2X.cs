#nullable enable

using System.Numerics;
using TombLib.LevelData.LevelOptions;
using TombLib.Utils;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What TR2X can do: everything of Tomb Raider II, and the differences here.</summary>
internal static class Tr2X
{
    public static EngineSpec Spec { get; } = Tr2.Spec with
    {
        Version = TRVersion.Game.TR2X,
        Name = "TR2X",
        AgentGuide = "trx.md",
        OwnLimits = TrxLimits.OfTr2X,

        Rooms = Tr2.Spec.Rooms with
        {
            Types = [RoomType.Normal, RoomType.Water, RoomType.Quicksand],
            HasReverb = true,
            MaxFlipGroup = static settings => settings.TrxUseAlternateGroups ? 9 : 14,
            FlipsAllRooms = static settings => !settings.TrxUseAlternateGroups,
            MaxFlipGroupInRoomPanel = 14,
            HasCold = true,
            HasDamage = true,
            HasVerticalPortalsToEveryRoom = true,
            PlaysPipeAsLarge = true
        },

        Sectors = Tr2.Spec.Sectors with
        {
            HasMonkeySwing = true,
            HasBeetle = true,
            HasTriggerTriggerer = true,
            HasMineCart = true,
            HasTriangles = true,
            HasSlidesInQuicksand = false
        },

        Lara = Tr2.Spec.Lara with
        {
            CanCrawl = true
        },

        Lights = Tr2.Spec.Lights with
        {
            // The default contrast; the player can choose 1.0 or 2.0.
            MaxRoomLight = 1.5f
        },

        Fog = Tr2.Spec.Fog with
        {
            DistanceFormula = DistanceFogFormula.FadesByDistance,

            // What the options of the player start with.
            DefaultDistance = new(Vector3.Zero, 22.0f, 30.0f),
            Script = FogScript.TrxGameFlow,
            ScriptGame = 2
        },

        Cameras = Tr2.Spec.Cameras with
        {
            Modes = [CameraInstanceMode.Default, CameraInstanceMode.Locked],
            WritesGlideOut = true,
            HasFlybys = static settings => !settings.TrxConvertFlybysToCinematicFrames,
            FlybyStopCamera = FlybyStopCamera.Last
        },

        Textures = Tr2.Spec.Textures with
        {
            BlendModes = static _ => TextureRules.ClassicBlendModes,
            HighestCompiledBlendMode = BlendMode.Additive
        },

        Options = Tr2.Spec.Options with
        {
            Used =
            [
                .. Tr2.Spec.Options.Used,
                LevelOption.TrxTextureBitDepth,
                LevelOption.TrxConvertFlybysToCinematicFrames,
                LevelOption.TrxUseAlternateGroups
            ]
        },

        Objects = Tr2.Spec.Objects with
        {
            HasLuaNames = true,
            HasLuaProperties = true
        },

        Triggers = Tr2.Spec.Triggers with
        {
            Types = [.. Tr2.Spec.Triggers.Types, TriggerType.HeavySwitch, TriggerType.HeavyAntitrigger, TriggerType.Monkey, TriggerType.Crawl, TriggerType.Climb],
            TargetTypes = [.. Tr2.Spec.Triggers.TargetTypes, TriggerTargetType.FlyByCamera],
            MaxFlipMap = null,
            HasSignedTimer = true
        },

        Sounds = Tr2.Spec.Sounds with
        {
            HasMainSfx = false,
            HasGrowingMap = true
        }
    };
}
