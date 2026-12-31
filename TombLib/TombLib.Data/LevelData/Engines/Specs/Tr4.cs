#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What Tomb Raider: The Last Revelation can do.</summary>
internal static class Tr4
{
    public static EngineSpec Spec { get; } = new()
    {
        Version = TRVersion.Game.TR4,
        Name = "TR4",
        AgentGuide = null,

        OwnLimits = new Dictionary<Limit, int>
        {
            // The original game has a table of 256 moveables. The number in the catalog of the game is the one of TRNG, which made the table larger.
            [Limit.ItemMaxCount] = 256,

            // The clip flags of the vertices of a room have a table of 8192 places. The catalog says 65536.
            [Limit.RoomVertexCount] = 8192,

            // The game reads 14 bits of the texture info of a room face, and 15 bits of that of an object. The catalog says 32767.
            [Limit.TexInfos] = 16384
        },

        Rooms = new()
        {
            Types = [RoomType.Normal, RoomType.Water],
            HasLightEffect = true,
            IgnoresLightEffect = false,
            HasFlickerAndSunset = false,
            GlowsWaterItself = false,
            HasVertexEffects = true,
            HasReverb = true,
            Reverb = ReverbSupport.NotInOriginal,
            ReverbCount = static settings => (settings.GameEnableExtraReverbPresets ? StringEnums.ExtraReverberationTypes : StringEnums.ReverberationTypes).Count,
            PlaysPipeAsLarge = false,
            MaxFlipGroup = static _ => 9,
            FlipsAllRooms = static _ => false,
            MaxFlipGroupInRoomPanel = 9,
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
            // GAME_PIECE1. The creatures and the vehicles have the slots below it.
            ObjectLighting = new Tr4ObjectLighting(firstProp: 108),
            MaxFileIntensity = (ushort)short.MaxValue,
            DynamicShadowCasters = [],
            HasColor = true,
            RoomLightDepth = static _ => LightColorDepth.Bits15,
            BrightRoomLight = BrightLight.AddsQuarter,
            MaxRoomLight = 2.0f,
            ObjectColorDepth = LightColorDepth.Bits15,
            HasFogBulbColor = false
        },

        Fog = new()
        {
            BulbFormula = FogBulbFormula.FadesAroundLineOfSight,
            MaxVisibleBulbs = 5,
            BulbReach = 20.0f,
            DistanceFormula = DistanceFogFormula.FadesByDepth,
            DefaultDistance = new(Vector3.Zero, FogRules.ClassicStart, FogRules.ClassicEnd),
            HasBulbsOrDistanceColor = true,
            Script = FogScript.Tr4Script
        },

        Cameras = new()
        {
            Modes = [CameraInstanceMode.Default, CameraInstanceMode.Locked],

            // The game reads the bit of a locked camera, which a sniper camera has too, and does not know the other bit.
            ModesInFile = new Dictionary<CameraInstanceMode, CameraInstanceMode> { [CameraInstanceMode.Sniper] = CameraInstanceMode.Locked },
            HasGlideOut = false,
            WritesGlideOut = false,
            HasFlybys = static _ => true,
            MaxFlybySequence = 7,
            MaxFlybyCameras = 128,
            MaxTrackingFlybyCameras = 16,
            HasFlybyVignette = false,
            DrawsFlybyVignette = false,
            CanHideLaraInFlybys = false,
            HasFlybyFadeIn = false,
            HasFlybyFadeOut = false,
            FlybyStopCamera = FlybyStopCamera.AtSequenceNumber,
            HasSmoothPause = false,
            HasDepthOfField = false
        },

        Textures = new()
        {
            HasFootStepSounds = true,
            LastFootStepSound = TextureFootStep.Type.OldMetal,
            HasFontTexture = true,
            HasSkyTexture = true,
            HasExtraSprites = false,
            PageLimit = null,
            MaxFaceSpan = TextureRules.ClassicFaceSpan,
            HasBumpMaps = true,
            GetsBumpMaps = true,
            HasDoubleSidedFaces = true,
            HasFaceForEachSide = false,
            HasMaterials = false,
            HasAlphaBlending = false,
            BlendModes = static settings => settings.GameEnableExtraBlendingModes == true ? [.. TextureRules.ClassicBlendModes, BlendMode.Subtract, BlendMode.Exclude, BlendMode.Screen, BlendMode.Lighten] : TextureRules.ClassicBlendModes,
            WadBlendModes = [.. TextureRules.ClassicBlendModes, BlendMode.Subtract, BlendMode.Exclude, BlendMode.Screen, BlendMode.Lighten],
            HighestCompiledBlendMode = null,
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
                LevelOption.QuickStart,
                LevelOption.ExtraBlendingModes,
                LevelOption.ExtraReverbPresets,
                LevelOption.AggressiveTexturePacking,
                LevelOption.AggressiveFloordataPacking,
                LevelOption.RemapAnimatedTextures,
                LevelOption.RearrangeVerticalRooms,
                LevelOption.Dither16BitTextures,
                LevelOption.FontAndSky
            ]
        },

        Objects = new()
        {
            HasMoveableOcb = true,
            HasAiObjects = true,
            HasBridgesOfAnyAngle = false,
            BridgeEdge = 1023,
            SlotsWithHolsterForHead = [3, 4, 5],
            TeethSpikesSlot = 132,
            SleepingMoveables = SleepingSlots.OfTr4,
            OpeningMoveables = OpeningSlots.OfTr4,
            Emitters = EmitterSlots.OfTr4,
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
            HorizonSlot = 459,
            WaterfallSlots = [423, 424, 425],
            OpticsSlots = [461, 462],

            // The fire rope and ANIMATING12 to ANIMATING16, and the switch that Lara turns.
            SlotsWithoutCollision = [147, 449, 451, 453, 455, 457],
            SlotsWithFixedWidth = [316],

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
            Types = [.. TriggerRules.ClassicTypes, TriggerType.HeavySwitch, TriggerType.HeavyAntitrigger, TriggerType.Monkey],
            TargetTypes = [.. TriggerRules.ClassicTargetTypes, TriggerTargetType.FlyByCamera],
            MaxFlipMap = 9,
            FlipOnNeedsCodeBits = true,
            FlipEffects = FlipEffectSet.Tr4,
            HasFloodSound = true,
            HasPlugins = false,
            HasExtraValue = false,
            HasScriptText = false,
            KeepsTimerOfEffects = false,
            HasSignedTimer = true,
            HasFinishTimer = true,
            NeedsOcbForPickup = true,
            FinishesToNextLevelOnly = false,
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
            LevelExtension = ".tr4",
            HasScriptDirectory = false,
            HasLuaScript = false,
            SoundCatalog = "Sounds.tr4.xml",
            SampleFolder = "TR4"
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
            Movements = EnemyMovementTables.OfTr4,
            EnemiesNotKnown = EnemyMovementTables.NotKnownInTr4
        }
    };
}
