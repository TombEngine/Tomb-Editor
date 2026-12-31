#nullable enable

using System.Collections.Generic;
using System.IO;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What Tomb Engine can do.</summary>
internal static class TombEngine
{
    public static EngineSpec Spec { get; } = new()
    {
        Version = TRVersion.Game.TombEngine,
        Name = "Tomb Engine",
        AgentGuide = "tombengine.md",

        // SOUND_MAX_SAMPLES in Sound/sound.h of the engine, which loads no sample above it.
        OwnLimits = new Dictionary<Limit, int>
        {
            [Limit.SoundSampleCount] = 8192
        },

        Rooms = new()
        {
            Types = [RoomType.Normal, RoomType.Water, RoomType.Quicksand],
            HasLightEffect = true,
            IgnoresLightEffect = false,
            HasFlickerAndSunset = false,
            GlowsWaterItself = false,
            HasVertexEffects = true,
            HasReverb = true,
            Reverb = ReverbSupport.Played,
            ReverbCount = static _ => StringEnums.ReverberationTypes.Count,
            PlaysPipeAsLarge = false,
            MaxFlipGroup = static _ => 254,
            FlipsAllRooms = static _ => false,
            MaxFlipGroupInRoomPanel = 254,
            HasSkyAndOutside = true,
            HasLensFlareSwitch = true,
            HasCold = true,
            HasDamage = true,
            HasCausticsSwitch = true,
            HasVerticalPortalsToEveryRoom = true,
            MoreRoomVerticesNote = null
        },

        Sectors = new()
        {
            HasClimbing = true,
            HasMonkeySwing = true,
            HasBeetle = true,
            HasTriggerTriggerer = true,
            HasMineCart = false,
            HasMechanicalBeetle = true,
            HasTriangles = true,
            HasUnevenDiagonalSteps = true,
            HasCrossingDiagonalSteps = true,

            // FloorInfo::IsSurfaceDiagonalStep in Game/collision/floordata.cpp. Only the floor is asked: by the collision of Lara (Game/collision/collide_room.cpp) and by the traps that look for
            // their next sector (IsNextSectorValid in Game/misc.cpp).
            MissesStepsThatCrossInTheMiddle = true,
            HasDiagonalXEqualsZAtHighX = true,

            SlideRule = Sector.SlopeCalculationMode.TombEngine,
            HasSlidesInQuicksand = false,
            HeightGrain = 1
        },

        Lara = new()
        {
            CanCrawl = true,
            StartsWithCrawling = true,
            HasRopesAndPoles = true
        },

        Lights = new()
        {
            MoveableLights = [LightType.Point, LightType.Shadow, LightType.Spot, LightType.Sun, LightType.FogBulb],
            ObjectLighting = new TombEngineObjectLighting(),
            MaxFileIntensity = null,
            DynamicShadowCasters = [LightType.Point, LightType.Spot],
            HasColor = true,
            RoomLightDepth = static _ => LightColorDepth.Full,
            BrightRoomLight = BrightLight.BrightensTexture,
            MaxRoomLight = 2.0f,
            ObjectColorDepth = LightColorDepth.Full,
            HasFogBulbColor = true
        },

        Fog = new()
        {
            BulbFormula = FogBulbFormula.AddsAlongLineOfSightByBrightness,
            MaxVisibleBulbs = 32,
            BulbReach = null,
            DistanceFormula = DistanceFogFormula.FadesByDistanceAndBrightness,
            DefaultDistance = null,
            HasBulbsOrDistanceColor = false,
            Script = FogScript.TombEngineGameFlow
        },

        Cameras = new()
        {
            Modes = [CameraInstanceMode.Default, CameraInstanceMode.Locked],
            HasGlideOut = false,
            WritesGlideOut = true,
            HasFlybys = static _ => true,
            MaxFlybySequence = CameraRules.MaxFlybyNumber,
            MaxFlybyCameras = null,
            MaxTrackingFlybyCameras = null,
            HasFlybyVignette = true,
            DrawsFlybyVignette = false,
            CanHideLaraInFlybys = true,
            HasFlybyFadeIn = true,
            HasFlybyFadeOut = true,
            FlybyStopCamera = FlybyStopCamera.First,
            HasSmoothPause = true,
            HasDepthOfField = true
        },

        Textures = new()
        {
            HasFootStepSounds = true,
            LastFootStepSound = TextureFootStep.Type.Custom8,
            HasFontTexture = false,
            HasSkyTexture = true,
            HasExtraSprites = false,
            PageLimit = Limit.TexPageSize,
            MaxFaceSpan = 1024.0f,
            HasBumpMaps = true,
            GetsBumpMaps = true,
            HasDoubleSidedFaces = true,
            HasFaceForEachSide = true,
            HasMaterials = true,
            HasAlphaBlending = true,
            BlendModes = static _ => [.. TextureRules.ClassicBlendModes, BlendMode.Subtract, BlendMode.Exclude, BlendMode.Screen, BlendMode.Lighten, BlendMode.AlphaTest, BlendMode.Distortion],
            WadBlendModes = [.. TextureRules.ClassicBlendModes, BlendMode.Subtract, BlendMode.Exclude, BlendMode.Screen, BlendMode.Lighten, BlendMode.AlphaTest, BlendMode.Distortion],
            HighestCompiledBlendMode = null,
            AnimatedTextureKinds = [AnimatedTextureAnimationType.Frames, AnimatedTextureAnimationType.Video, AnimatedTextureAnimationType.UVRotate],
            HasScriptedUvRotate = false,
            HasUvRotateDirection = true,
            MaxAnimatedFrames = null,
            MoreTextureInfosNote = null
        },

        Options = new()
        {
            Used =
            [
                LevelOption.CompressTextures,
                LevelOption.FontAndSky
            ]
        },

        Objects = new()
        {
            HasMoveableOcb = true,
            HasAiObjects = true,
            HasBridgesOfAnyAngle = true,
            BridgeEdge = 1024,
            SlotsWithHolsterForHead = [],
            TeethSpikesSlot = null,
            SleepingMoveables = SleepingSlots.OfTombEngine,
            OpeningMoveables = OpeningSlots.OfTombEngine,
            Emitters = EmitterSlots.OfTombEngine,
            HasStaticOcb = false,
            HasStaticScale = true,
            HasMoveableTilt = true,
            HasTintOnEveryMesh = true,
            MixesTintWithRoomLight = true,
            TintReplacesRoomLight = false,
            HasNoReflectionFlag = true,
            HasItemGroups = false,
            HasSpritePickups = false,
            HasRoomSprites = false,
            RoomSpriteTint = RoomSpriteTint.None,
            HasVolumes = true,
            HasAlphaTestOfImportedGeometry = true,
            HasPortalMirror = true,
            HasScriptIds = false,
            HasLuaNames = true,
            HasLuaNamesOnEveryObject = true,
            HasLuaProperties = true,
            HasLuaPropertiesOfSubstitute = false
        },

        Wads = new()
        {
            HasTombEngineSlots = true,
            HorizonSlot = 1350,
            WaterfallSlots = [],
            OpticsSlots = [],
            SlotsWithoutCollision = [],
            SlotsWithFixedWidth = [],
            HasSkinnedMeshes = true,
            HasMeshLightingTypes = false,
            HasVertexColors = true,
            HasSkinJointVertexLimit = false,
            HasShatterOnStatics = true,
            HasMaterialsAndAnimatedTextures = true,
            UvMappedPageSize = 4096,
            HasAnimationBlending = true,
            HasRootMotion = true,
            HasKeyFrameLimit = false,
            HasUnlimitedMeshReach = true,
            AnimCommands = [.. WadRules.ClassicAnimCommands, WadAnimCommandType.DisableInterpolation],
            SoundConditions = [WadSoundEnvironmentType.Always, WadSoundEnvironmentType.Land, WadSoundEnvironmentType.Water, WadSoundEnvironmentType.Quicksand, WadSoundEnvironmentType.Underwater],
            HasFootConditions = false,
            BackwardStates = [5, 16, 23, 25, 32, 47, 86, 163]
        },

        Triggers = new()
        {
            Types = [.. TriggerRules.ClassicTypes, TriggerType.HeavySwitch, TriggerType.HeavyAntitrigger, TriggerType.Monkey, TriggerType.TightRope, TriggerType.Crawl, TriggerType.Climb],
            TargetTypes = [.. TriggerRules.ClassicTargetTypes, TriggerTargetType.FlyByCamera, TriggerTargetType.VolumeEvent, TriggerTargetType.GlobalEvent],
            MaxFlipMap = null,
            FlipOnNeedsCodeBits = true,
            FlipEffects = FlipEffectSet.AnyNumber,
            HasFloodSound = false,
            HasPlugins = false,
            HasExtraValue = false,
            HasScriptText = false,
            KeepsTimerOfEffects = false,
            HasSignedTimer = true,
            HasFinishTimer = true,
            NeedsOcbForPickup = true,
            FinishesToNextLevelOnly = false,
            HasOneShotEffects = false,
            HasOneShotAudio = false
        },

        Sounds = new()
        {
            HasMainSfx = false,
            NeedsSamples = false,
            HasAreas = false,
            MapLimit = Limit.SoundMapSize,
            HasGrowingMap = false,
            HasOwnBoatSounds = false
        },

        Files = new()
        {
            LevelExtension = ".ten",
            HasScriptDirectory = false,
            HasLuaScript = true,
            SoundCatalog = Path.Combine("TEN Sound Catalogs", "TEN_ALL_SOUNDS.xml"),
            SampleFolder = null
        },

        Enemies = new()
        {
            UsesMonkeySwings = true,
            UsesJumps = true,
            HasSlopeBoxes = true,
            HasWaterZones = true,
            PicksZoneByKind = true,
            ReadsHumanZone = true,
            FlyersSearchEveryBox = true,
            BoxFlagBlocksFromStart = true,
            RoomLookupHeight = 1,
            RoomLookupHeightOfSwimmers = 1,
            Movements = EnemyMovementTables.OfTombEngine
        }
    };
}
