#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What Tomb Raider III can do.</summary>
internal static class Tr3
{
    public static EngineSpec Spec { get; } = new()
    {
        Version = TRVersion.Game.TR3,
        Name = "TR3",
        AgentGuide = null,

        // The renderer of the original game turns the vertices of a room into a table of 1500 places. The catalog of the game says 65536.
        OwnLimits = new Dictionary<Limit, int> { [Limit.RoomVertexCount] = 1500 },

        Rooms = new()
        {
            Types = [RoomType.Normal, RoomType.Water, RoomType.Quicksand],
            HasLightEffect = true,
            IgnoresLightEffect = false,
            HasFlickerAndSunset = false,
            GlowsWaterItself = false,
            HasVertexEffects = true,
            HasReverb = true,
            Reverb = ReverbSupport.NotInOriginal,
            ReverbCount = static _ => StringEnums.ReverberationTypes.Count,
            PlaysPipeAsLarge = false,
            MaxFlipGroup = static _ => 0,
            FlipsAllRooms = static _ => true,
            MaxFlipGroupInRoomPanel = 0,
            HasSkyAndOutside = true,
            HasLensFlareSwitch = false,
            HasCold = false,
            HasDamage = false,
            HasCausticsSwitch = false,
            HasVerticalPortalsToEveryRoom = false,
            MoreRoomVerticesNote = "The TR3 exe that comes with Tomb Editor has room for 12000, so you can go on if you ship that one with your level."
        },

        Sectors = new()
        {
            HasClimbing = true,
            HasMonkeySwing = true,
            HasBeetle = true,
            HasTriggerTriggerer = true,
            HasMineCart = true,
            HasMechanicalBeetle = false,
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
            HasRopesAndPoles = false
        },

        Lights = new()
        {
            MoveableLights = [LightType.Point, LightType.Sun],
            ObjectLighting = new Tr3ObjectLighting(shareOfRoomLight: 1.0f),
            MaxFileIntensity = ushort.MaxValue,
            DynamicShadowCasters = [],
            HasColor = true,
            RoomLightDepth = static _ => LightColorDepth.Bits15,
            BrightRoomLight = BrightLight.BrightensTexture,
            // As TRX draws it. The old game shows all light at about half of that.
            MaxRoomLight = 2.0f,
            ObjectColorDepth = LightColorDepth.Bits15,
            HasFogBulbColor = false
        },

        Fog = new()
        {
            BulbFormula = FogBulbFormula.None,
            MaxVisibleBulbs = 0,
            BulbReach = null,
            DistanceFormula = DistanceFogFormula.FadesByDepth,
            DefaultDistance = new(Vector3.Zero, FogRules.ClassicStart, FogRules.ClassicEnd),
            HasBulbsOrDistanceColor = false,
            Script = FogScript.None
        },

        Cameras = new()
        {
            Modes = [CameraInstanceMode.Default],

            // The game reads nothing of a camera but whether it was used up.
            ModesInFile = new Dictionary<CameraInstanceMode, CameraInstanceMode>
            {
                [CameraInstanceMode.Locked] = CameraInstanceMode.Default,
                [CameraInstanceMode.Sniper] = CameraInstanceMode.Default
            },
            HasGlideOut = false,
            WritesGlideOut = false,
            HasFlybys = static _ => false,
            MaxFlybySequence = CameraRules.MaxFlybyNumber,
            MaxFlybyCameras = null,
            MaxTrackingFlybyCameras = null,
            HasFlybyVignette = false,
            DrawsFlybyVignette = false,
            CanHideLaraInFlybys = false,
            HasFlybyFadeIn = false,
            HasFlybyFadeOut = false,
            FlybyStopCamera = FlybyStopCamera.None,
            HasSmoothPause = false,
            HasDepthOfField = false
        },

        Textures = new()
        {
            HasFootStepSounds = true,
            LastFootStepSound = TextureFootStep.Type.OldMetal,
            HasFontTexture = false,
            HasSkyTexture = false,
            HasExtraSprites = false,
            PageLimit = null,
            MaxFaceSpan = TextureRules.ClassicFaceSpan,
            HasBumpMaps = false,
            GetsBumpMaps = false,
            HasDoubleSidedFaces = true,
            HasFaceForEachSide = false,
            HasMaterials = false,
            HasAlphaBlending = false,
            BlendModes = static _ => TextureRules.ClassicBlendModes,
            WadBlendModes = TextureRules.ClassicBlendModes,
            HighestCompiledBlendMode = BlendMode.Additive,
            AnimatedTextureKinds = [AnimatedTextureAnimationType.Frames],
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
                LevelOption.Dither16BitTextures
            ]
        },

        Objects = new()
        {
            HasMoveableOcb = false,
            HasAiObjects = false,
            HasBridgesOfAnyAngle = false,
            BridgeEdge = 1024,
            SlotsWithHolsterForHead = [3, 6, 7, 8, 9],
            TeethSpikesSlot = null,
            SleepingMoveables = SleepingSlots.OfTr3,
            OpeningMoveables = OpeningSlots.OfTr3,
            Emitters = EmitterSlots.OfTr3,
            HasStaticOcb = false,
            HasStaticScale = false,
            HasMoveableTilt = false,
            HasTintOnEveryMesh = false,
            MixesTintWithRoomLight = false,
            TintReplacesRoomLight = false,
            HasNoReflectionFlag = false,
            HasItemGroups = false,
            HasSpritePickups = false,
            HasRoomSprites = true,
            RoomSpriteTint = RoomSpriteTint.Color,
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
            HorizonSlot = 355,
            WaterfallSlots = [],
            OpticsSlots = [],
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
            Types = TriggerRules.ClassicTypes,
            TargetTypes = TriggerRules.ClassicTargetTypes,
            MaxFlipMap = 9,
            FlipOnNeedsCodeBits = true,
            FlipEffects = FlipEffectSet.AnyNumber,
            FlippingEffects = [13],
            // Tony Firehands turns one while he explodes.
            FlippingSlots = [73],
            // The springboard, which the catalog does not list.
            CarryingSlots = [115],
            HasFloodSound = false,
            HasPlugins = false,
            HasExtraValue = false,
            HasScriptText = false,
            KeepsTimerOfEffects = false,
            HasSignedTimer = true,
            HasFinishTimer = false,
            NeedsOcbForPickup = false,
            FinishesToNextLevelOnly = false,
            HasOneShotEffects = false,
            HasOneShotAudio = true
        },

        Sounds = new()
        {
            HasMainSfx = true,
            NeedsSamples = true,
            HasAreas = false,
            MapLimit = Limit.SoundMapSize,
            HasGrowingMap = false,
            HasOwnBoatSounds = false
        },

        Files = new()
        {
            LevelExtension = ".tr2",
            HasScriptDirectory = false,
            HasLuaScript = false,
            SoundCatalog = "Sounds.tr3.xml",
            SampleFolder = null
        },

        Enemies = new()
        {
            UsesMonkeySwings = true,
            UsesJumps = false,
            HasSlopeBoxes = false,
            HasWaterZones = false,
            PicksZoneByKind = false,
            ReadsHumanZone = true,
            FlyersSearchEveryBox = true,
            BoxFlagBlocksFromStart = true,
            RoomLookupHeight = 512,
            RoomLookupHeightOfSwimmers = 0,
            Movements = EnemyMovementTables.OfTr3
        }
    };
}
