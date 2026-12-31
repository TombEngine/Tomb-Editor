#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What Tomb Raider II can do.</summary>
internal static class Tr2
{
    public static EngineSpec Spec { get; } = new()
    {
        Version = TRVersion.Game.TR2,
        Name = "TR2",
        AgentGuide = null,

        // The renderer of the original game turns the vertices of a room into a table of 1500 places. The catalog of the game says 65536.
        OwnLimits = new Dictionary<Limit, int> { [Limit.RoomVertexCount] = 1500 },

        Rooms = new()
        {
            Types = [RoomType.Normal, RoomType.Water],
            HasLightEffect = true,
            IgnoresLightEffect = false,
            HasFlickerAndSunset = true,
            GlowsWaterItself = true,
            HasVertexEffects = false,
            HasReverb = false,
            Reverb = ReverbSupport.Played,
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
            MoreRoomVerticesNote = null
        },

        Sectors = new()
        {
            HasClimbing = true,
            HasMonkeySwing = false,
            HasBeetle = false,
            HasTriggerTriggerer = false,
            HasMineCart = false,
            HasMechanicalBeetle = false,
            HasTriangles = false,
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
            CanCrawl = false,
            StartsWithCrawling = false,
            HasRopesAndPoles = false
        },

        Lights = new()
        {
            MoveableLights = [LightType.Point],
            ObjectLighting = new Tr2ObjectLighting(),
            MaxFileIntensity = (ushort)short.MaxValue,
            DynamicShadowCasters = [],
            HasColor = false,
            RoomLightDepth = static _ => LightColorDepth.Gray,
            BrightRoomLight = BrightLight.BrightensTexture,
            // The old game draws its textures no brighter than they are.
            MaxRoomLight = 1.0f,
            ObjectColorDepth = LightColorDepth.Gray,
            HasFogBulbColor = false
        },

        Fog = new()
        {
            BulbFormula = FogBulbFormula.None,
            MaxVisibleBulbs = 0,
            BulbReach = null,
            DistanceFormula = DistanceFogFormula.LowersLightByDepth,
            DefaultDistance = new(Vector3.Zero, FogRules.ClassicStart, FogRules.ClassicEnd),
            HasBulbsOrDistanceColor = false,
            Script = FogScript.None
        },

        Cameras = new()
        {
            Modes = [CameraInstanceMode.Default],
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
            HasFootStepSounds = false,
            LastFootStepSound = TextureFootStep.Type.Custom2,
            HasFontTexture = false,
            HasSkyTexture = false,
            HasExtraSprites = false,
            PageLimit = null,
            MaxFaceSpan = TextureRules.ClassicFaceSpan,
            HasBumpMaps = false,
            GetsBumpMaps = false,
            HasDoubleSidedFaces = false,
            HasFaceForEachSide = true,
            HasMaterials = false,
            HasAlphaBlending = false,
            BlendModes = static settings => settings.GameEnableExtraBlendingModes == true ? TextureRules.ClassicBlendModes : [BlendMode.Normal],
            WadBlendModes = TextureRules.ClassicBlendModes,
            HighestCompiledBlendMode = BlendMode.AlphaTest,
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
            SlotsWithHolsterForHead = [3, 6, 7, 8],
            TeethSpikesSlot = null,
            SleepingMoveables = SleepingSlots.OfTr2,
            OpeningMoveables = OpeningSlots.OfTr2,
            Emitters = EmitterSlots.OfTr2,
            HasStaticOcb = false,
            HasStaticScale = false,
            HasMoveableTilt = false,
            HasTintOnEveryMesh = false,
            MixesTintWithRoomLight = false,
            TintReplacesRoomLight = true,
            HasNoReflectionFlag = false,
            HasItemGroups = false,
            HasSpritePickups = true,
            HasRoomSprites = true,
            RoomSpriteTint = RoomSpriteTint.Brightness,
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
            HorizonSlot = 254,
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
            // The big bowl of the Ice Palace.
            FlippingSlots = [71],
            HasFloodSound = false,
            HasPlugins = false,
            HasExtraValue = false,
            HasScriptText = false,
            KeepsTimerOfEffects = false,
            HasSignedTimer = false,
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
            SoundCatalog = "Sounds.tr2.xml",
            SampleFolder = null
        },

        Enemies = new()
        {
            UsesMonkeySwings = false,
            UsesJumps = false,
            HasSlopeBoxes = true,
            HasWaterZones = false,
            PicksZoneByKind = false,
            ReadsHumanZone = true,
            FlyersSearchEveryBox = false,
            BoxFlagBlocksFromStart = false,
            RoomLookupHeight = 512,
            RoomLookupHeightOfSwimmers = 0,
            Movements = EnemyMovementTables.OfTr2
        }
    };
}
