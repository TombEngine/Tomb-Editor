#nullable enable

using System.Numerics;
using TombLib.LevelData.LevelOptions;
using TombLib.Utils;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What TR1X can do: everything of Tomb Raider, and the differences here.</summary>
internal static class Tr1X
{
    public static EngineSpec Spec { get; } = Tr1.Spec with
    {
        Version = TRVersion.Game.TR1X,
        Name = "TR1X",
        AgentGuide = "trx.md",
        OwnLimits = TrxLimits.OfTr1X,

        Rooms = Tr1.Spec.Rooms with
        {
            Types = [RoomType.Normal, RoomType.Water, RoomType.Quicksand],
            HasReverb = true,
            MaxFlipGroup = static _ => 9,
            FlipsAllRooms = static settings => !settings.TrxUseAlternateGroups,
            MaxFlipGroupInRoomPanel = 9,
            HasSkyAndOutside = true,
            HasCold = true,
            HasDamage = true,
            HasVerticalPortalsToEveryRoom = true,
            PlaysPipeAsLarge = true
        },

        Sectors = Tr1.Spec.Sectors with
        {
            HasClimbing = true,
            HasMonkeySwing = true,
            HasBeetle = true,
            HasTriggerTriggerer = true,
            HasMineCart = true,
            HasTriangles = true,
            HasSlidesInQuicksand = false
        },

        Lara = Tr1.Spec.Lara with
        {
            CanCrawl = true
        },

        Fog = Tr1.Spec.Fog with
        {
            DistanceFormula = DistanceFogFormula.FadesByDistance,

            // What the options of the player start with.
            DefaultDistance = new(Vector3.Zero, 22.0f, 30.0f),
            Script = FogScript.TrxGameFlow,
            ScriptGame = 1
        },

        Cameras = Tr1.Spec.Cameras with
        {
            Modes = [CameraInstanceMode.Default, CameraInstanceMode.Locked],
            WritesGlideOut = true,
            HasFlybys = static settings => !settings.TrxConvertFlybysToCinematicFrames,
            FlybyStopCamera = FlybyStopCamera.Last
        },

        Textures = Tr1.Spec.Textures with
        {
            BlendModes = static _ => TextureRules.ClassicBlendModes,
            HighestCompiledBlendMode = BlendMode.Additive
        },

        Options = Tr1.Spec.Options with
        {
            Used =
            [
                .. Tr1.Spec.Options.Used,
                LevelOption.Dither16BitTextures,
                LevelOption.TrxTextureBitDepth,
                LevelOption.TrxConvertFlybysToCinematicFrames,
                LevelOption.TrxUseAlternateGroups
            ]
        },

        Objects = Tr1.Spec.Objects with
        {
            OpeningMoveables = OpeningSlots.OfTr1X,
            MaxStaticSlot = null,
            NeedsLightForSpritePickups = false,
            HasLuaNames = true,
            HasLuaProperties = true
        },

        Wads = Tr1.Spec.Wads with
        {
            HorizonSlot = 184
        },

        Triggers = Tr1.Spec.Triggers with
        {
            Types = [.. TriggerRules.ClassicTypes, TriggerType.HeavySwitch, TriggerType.HeavyAntitrigger, TriggerType.Monkey, TriggerType.Crawl, TriggerType.Climb],
            MisreadTypes = [],
            TargetTypes = [.. Tr1.Spec.Triggers.TargetTypes, TriggerTargetType.FlyByCamera],
            HarmlessFlipEffects = null,
            NeedsFlipForEffects = false,
            IgnoresTimerOfEffects = false,
            HasSignedTimer = true,

            // The number names a level of the script, and 0 stands for the next one.
            FinishesToNextLevelOnly = false,
            HasFixedLevelOrder = false
        },

        Sounds = Tr1.Spec.Sounds with
        {
            HasGrowingMap = true
        }
    };
}
