#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What Tomb Raider Chronicles can do.</summary>
internal static class Tr5
{
    public static EngineSpec Spec { get; } = new()
    {
        Version = TRVersion.Game.TR5,
        Name = "TR5",
        AgentGuide = null,

        // The game reads 14 bits of the texture info of a room face, and 15 bits of that of an object. The catalog says 32767.
        OwnLimits = new Dictionary<Limit, int> { [Limit.TexInfos] = 16384 },

        Rooms = new()
        {
            Types = [RoomType.Normal, RoomType.Water],
            HasLightEffect = true,
            IgnoresLightEffect = true,
            HasFlickerAndSunset = false,
            GlowsWaterItself = false,
            HasVertexEffects = true,
            HasReverb = true,
            Reverb = ReverbSupport.NotInOriginal,
            ReverbCount = static _ => StringEnums.ReverberationTypes.Count,
            PlaysPipeAsLarge = false,
            MaxFlipGroup = static _ => 14,
            FlipsAllRooms = static _ => false,
            MaxFlipGroupInRoomPanel = 14,
            HasSkyAndOutside = true,
            HasLensFlareSwitch = true,
            HasCold = false,
            HasDamage = false,
            HasCausticsSwitch = false,
            HasVerticalPortalsToEveryRoom = false,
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
            HasUnevenDiagonalSteps = false,
            HasCrossingDiagonalSteps = false,
            MissesStepsThatCrossInTheMiddle = false,
            HasDiagonalXEqualsZAtHighX = false,
            SlideRule = Sector.SlopeCalculationMode.Legacy,
            HasSlidesInQuicksand = true,
            HeightGrain = Level.FullClickHeight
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
            ObjectLighting = new Tr5ObjectLighting(),
            MaxFileIntensity = ushort.MaxValue,
            DynamicShadowCasters = [],
            HasColor = true,
            RoomLightDepth = static _ => LightColorDepth.Full,
            BrightRoomLight = BrightLight.AddsQuarter,
            MaxRoomLight = 2.0f,
            ObjectColorDepth = LightColorDepth.Bits15,
            HasFogBulbColor = true
        },

        Fog = new()
        {
            BulbFormula = FogBulbFormula.AddsAlongLineOfSight,

            // The game counts them for each room and each object.
            MaxVisibleBulbs = 16,
            BulbReach = 20.0f,

            // The source that is known has added a distance fog, and what the old game did is not known.
            DistanceFormula = DistanceFogFormula.None,
            DefaultDistance = null,
            HasBulbsOrDistanceColor = false,
            Script = FogScript.None
        },

        Cameras = new()
        {
            Modes = [CameraInstanceMode.Default, CameraInstanceMode.Locked, CameraInstanceMode.Sniper],
            HasGlideOut = false,
            WritesGlideOut = false,
            HasFlybys = static _ => true,
            MaxFlybySequence = 15,
            MaxFlybyCameras = 256,
            MaxTrackingFlybyCameras = 16,
            HasFlybyVignette = true,
            DrawsFlybyVignette = true,
            CanHideLaraInFlybys = true,
            HasFlybyFadeIn = true,
            HasFlybyFadeOut = true,
            FlybyStopCamera = FlybyStopCamera.First,
            HasSmoothPause = false,
            HasDepthOfField = false
        },

        Textures = new()
        {
            HasFootStepSounds = true,
            LastFootStepSound = TextureFootStep.Type.Custom2,
            HasFontTexture = true,
            HasSkyTexture = true,
            HasExtraSprites = true,
            PageLimit = null,
            MaxFaceSpan = TextureRules.ClassicFaceSpan,
            HasBumpMaps = false,
            GetsBumpMaps = true,
            HasDoubleSidedFaces = true,
            HasFaceForEachSide = false,
            HasMaterials = false,
            HasAlphaBlending = false,
            BlendModes = static _ => TextureRules.ClassicBlendModes,
            WadBlendModes = TextureRules.ClassicBlendModes,
            HighestCompiledBlendMode = BlendMode.Additive,
            AnimatedTextureKinds = [AnimatedTextureAnimationType.Frames, AnimatedTextureAnimationType.UVRotate],
            HasScriptedUvRotate = false,
            HasUvRotateDirection = false,
            MaxAnimatedFrames = null,
            MoreTextureInfosNote = null
        },

        Options = new()
        {
            Used =
            [
                LevelOption.AggressiveTexturePacking,
                LevelOption.AggressiveFloordataPacking,
                LevelOption.RemapAnimatedTextures,
                LevelOption.RearrangeVerticalRooms,
                LevelOption.Dither16BitTextures,
                LevelOption.FontAndSky,
                LevelOption.Tr5LaraType,
                LevelOption.Tr5WeatherType
            ]
        },

        Objects = new()
        {
            HasMoveableOcb = true,
            HasAiObjects = true,
            HasBridgesOfAnyAngle = false,
            BridgeEdge = 1023,
            SlotsWithHolsterForHead = [3, 4, 5],
            TeethSpikesSlot = 117,
            SleepingMoveables = SleepingSlots.OfTr5,
            OpeningMoveables = OpeningSlots.OfTr5,
            Emitters = EmitterSlots.OfTr5,
            HasStaticOcb = false,
            HasStaticScale = false,
            HasMoveableTilt = false,
            HasTintOnEveryMesh = false,
            MixesTintWithRoomLight = false,
            TintReplacesRoomLight = false,
            HasNoReflectionFlag = false,
            HasItemGroups = false,
            HasSpritePickups = false,
            HasRoomSprites = false,
            RoomSpriteTint = RoomSpriteTint.None,
            HasVolumes = false,
            HasAlphaTestOfImportedGeometry = false,
            HasPortalMirror = false,
            HasScriptIds = false,
            HasLuaNames = false,
            HasLuaNamesOnEveryObject = false,
            HasLuaProperties = false,
            HasLuaPropertiesOfSubstitute = true
        },

        Wads = new()
        {
            HasTombEngineSlots = false,
            HorizonSlot = 454,
            WaterfallSlots = [410, 411, 412, 413, 414, 415],
            OpticsSlots = [456, 457],
            SlotsWithoutCollision = [],
            SlotsWithFixedWidth = [],
            HasSkinnedMeshes = false,
            HasMeshLightingTypes = true,
            HasVertexColors = false,
            HasSkinJointVertexLimit = true,
            HasShatterOnStatics = false,
            HasMaterialsAndAnimatedTextures = false,
            UvMappedPageSize = 256,
            HasAnimationBlending = false,
            HasRootMotion = false,
            HasKeyFrameLimit = true,
            HasUnlimitedMeshReach = false,
            AnimCommands = WadRules.ClassicAnimCommands,
            SoundConditions = [WadSoundEnvironmentType.Always, WadSoundEnvironmentType.Land, WadSoundEnvironmentType.Water],
            HasFootConditions = true,
            BackwardStates = [5, 16, 23, 25, 32, 47]
        },

        Triggers = new()
        {
            Types = [.. TriggerRules.ClassicTypes, TriggerType.HeavySwitch, TriggerType.HeavyAntitrigger, TriggerType.Monkey, TriggerType.Skeleton, TriggerType.TightRope, TriggerType.Crawl, TriggerType.Climb],
            TargetTypes = [.. TriggerRules.ClassicTargetTypes.Where(static type => type != TriggerTargetType.Secret), TriggerTargetType.FlyByCamera],
            IgnoredTargetTypes = [TriggerTargetType.Secret],
            MaxFlipMap = null,
            FlipOnNeedsCodeBits = false,
            FlipEffects = FlipEffectSet.AnyNumber,
            // The airlock switch turns one with a puzzle hole that has the OCB 998 at the same place (PuzzleDone).
            FlippingSlots = [274],
            HasFloodSound = false,
            HasPlugins = false,
            HasExtraValue = false,
            HasScriptText = false,
            KeepsTimerOfEffects = false,
            HasSignedTimer = true,
            HasFinishTimer = false,
            NeedsOcbForPickup = true,
            FinishesToNextLevelOnly = true,
            HasOneShotEffects = false,
            HasOneShotAudio = true
        },

        Sounds = new()
        {
            HasMainSfx = false,
            NeedsSamples = true,
            HasAreas = false,
            MapLimit = Limit.SoundMapSize,
            HasGrowingMap = false,
            HasOwnBoatSounds = false
        },

        Files = new()
        {
            LevelExtension = ".trc",
            HasScriptDirectory = false,
            HasLuaScript = false,
            SoundCatalog = "Sounds.tr5.xml",
            SampleFolder = "TR5"
        },

        Enemies = new()
        {
            UsesMonkeySwings = true,
            UsesJumps = true,
            HasSlopeBoxes = false,
            HasWaterZones = false,
            PicksZoneByKind = true,
            ReadsHumanZone = true,
            FlyersSearchEveryBox = true,
            BoxFlagBlocksFromStart = true,
            RoomLookupHeight = 32,
            RoomLookupHeightOfSwimmers = 32,
            Movements = EnemyMovementTables.OfTr5
        }
    };
}
