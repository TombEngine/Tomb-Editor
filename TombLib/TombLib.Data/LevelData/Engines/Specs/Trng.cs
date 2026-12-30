#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.LevelOptions;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What TRNG can do: everything of Tomb Raider: The Last Revelation, and the differences here.</summary>
internal static class Trng
{
    public static EngineSpec Spec { get; } = Tr4.Spec with
    {
        Version = TRVersion.Game.TRNG,
        Name = "TRNG",
        AgentGuide = "trng.md",

        // The limits that only TR4 has do not count here.
        OwnLimits = new Dictionary<Limit, int>
        {
            // Rooms and script IDs of rooms have 512 places in the engine, fewer than the catalog of its game says.
            [Limit.RoomMaxCount] = 512,

            // The table of the clip flags is the one of TR4, which TRNG leaves as it is.
            [Limit.RoomVertexCount] = 8192,

            // As in TR4, the game reads 14 bits of the texture info of a room face, unless a setting of the script makes it read 15.
            [Limit.TexInfos] = 16384
        },

        Rooms = Tr4.Spec.Rooms with
        {
            Types = [RoomType.Normal, RoomType.Water, RoomType.Quicksand, RoomType.Rain, RoomType.Snow],
            Reverb = ReverbSupport.WithPatch,
            HasCold = true,
            HasDamage = true,
            MaxFlipGroup = static _ => 14,
            FlipsAllRooms = static _ => false,
            MaxFlipGroupInRoomPanel = 14
        },

        Lights = Tr4.Spec.Lights with
        {
            RoomLightDepth = static settings => settings.Room32BitLighting ? LightColorDepth.Full : LightColorDepth.Bits15
        },

        Fog = Tr4.Spec.Fog with
        {
            MaxVisibleBulbs = 32,
            Script = FogScript.TrngScript
        },

        Cameras = Tr4.Spec.Cameras with
        {
            ModesInFile = new Dictionary<CameraInstanceMode, CameraInstanceMode>(),
            MaxFlybySequence = CameraRules.MaxFlybyNumber,
            MaxFlybyCameras = null,
            MaxTrackingFlybyCameras = null,
            HasGlideOut = true,
            WritesGlideOut = true
        },

        Textures = Tr4.Spec.Textures with
        {
            // FLEP gives the last two their sounds.
            LastFootStepSound = TextureFootStep.Type.Custom2,
            AnimatedTextureKinds = [AnimatedTextureAnimationType.Frames, AnimatedTextureAnimationType.UVRotate, AnimatedTextureAnimationType.PFrames],
            HasScriptedUvRotate = true,
            MaxAnimatedFrames = 16,
            MoreTextureInfosNote = "With the line \"Settings= SET_ACCEPT_EXTRA_TAILINFOS\" in the [Options] section of its script, TRNG has room for 32767. If your script has it, you can go on."
        },

        Options = Tr4.Spec.Options with
        {
            Used =
            [
                .. Tr4.Spec.Options.Used,
                LevelOption.Room32BitLighting
            ]
        },

        Objects = Tr4.Spec.Objects with
        {
            HasStaticOcb = true,
            HasItemGroups = true,
            HasScriptIds = true
        },

        Triggers = Tr4.Spec.Triggers with
        {
            Types = [.. TriggerRules.ClassicTypes, TriggerType.HeavySwitch, TriggerType.HeavyAntitrigger, TriggerType.ConditionNg],
            TargetTypes = [.. Tr4.Spec.Triggers.TargetTypes, TriggerTargetType.ActionNg, TriggerTargetType.FmvNg, TriggerTargetType.TimerfieldNg],
            MaxFlipMap = null,
            FlipEffects = FlipEffectSet.Extended,
            FlippingEffects = [124, 125, 126, 333, 334],
            HasPlugins = true,
            HasExtraValue = true,
            HasScriptText = true,
            KeepsTimerOfEffects = true,
            HasOneShotEffects = true
        },

        Sounds = Tr4.Spec.Sounds with
        {
            HasAreas = true,
            MapLimit = Limit.NG_SoundMapSize,
            HasOwnBoatSounds = true
        },

        Files = Tr4.Spec.Files with
        {
            HasScriptDirectory = true
        }
    };
}
