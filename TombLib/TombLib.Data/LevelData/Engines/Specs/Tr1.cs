#nullable enable

using System.Collections.Generic;
using System.Numerics;
using System.Linq;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What Tomb Raider can do.</summary>
internal static class Tr1
{
    public static EngineSpec Spec { get; } = new()
    {
        Version = TRVersion.Game.TR1,
        Name = "TR1",
        AgentGuide = null,

        // The renderer of the original game turns the vertices of a room into a table of 1500 places. The catalog of the game says 65536.
        OwnLimits = new Dictionary<Limit, int> { [Limit.RoomVertexCount] = 1500 },

        Rooms = new()
        {
            Types = [RoomType.Normal, RoomType.Water],
            HasLightEffect = false,
            IgnoresLightEffect = false,
            HasFlickerAndSunset = false,
            GlowsWaterItself = false,
            HasVertexEffects = false,
            HasReverb = false,
            Reverb = ReverbSupport.Played,
            ReverbCount = static _ => StringEnums.ReverberationTypes.Count,
            PlaysPipeAsLarge = false,
            MaxFlipGroup = static _ => 0,
            FlipsAllRooms = static _ => true,
            MaxFlipGroupInRoomPanel = 0,
            HasSkyAndOutside = false,
            HasLensFlareSwitch = false,
            HasCold = false,
            HasDamage = false,
            HasCausticsSwitch = false,
            HasVerticalPortalsToEveryRoom = false,
            MoreRoomVerticesNote = null
        },

        Sectors = new()
        {
            HasClimbing = false,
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
            // As bright as the light table of the level file gets, which the compiler writes.
            MaxRoomLight = 1.5f,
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
                LevelOption.RearrangeVerticalRooms
            ]
        },

        Objects = new()
        {
            HasMoveableOcb = false,
            HasAiObjects = false,
            HasBridgesOfAnyAngle = false,
            BridgeEdge = 1024,
            SlotsWithHolsterForHead = [2],
            TeethSpikesSlot = null,
            SleepingMoveables = SleepingSlots.OfTr1,
            OpeningMoveables = OpeningSlots.OfTr1,
            MaxStaticSlot = 49,
            Emitters = EmitterSlots.OfTr1,
            HasStaticOcb = false,
            HasStaticScale = false,
            HasMoveableTilt = false,
            HasTintOnEveryMesh = false,
            MixesTintWithRoomLight = false,
            TintReplacesRoomLight = true,
            HasNoReflectionFlag = false,
            HasItemGroups = false,
            HasSpritePickups = true,
            NeedsLightForSpritePickups = true,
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
            HorizonSlot = null,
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
            Types = [.. TriggerRules.ClassicTypes.Where(static type => type != TriggerType.Antitrigger)],
            MisreadTypes = [TriggerType.Antitrigger],
            TargetTypes = TriggerRules.ClassicTargetTypes,
            MaxFlipMap = 9,
            FlipOnNeedsCodeBits = true,
            FlipEffects = FlipEffectSet.AnyNumber,
            // The flip map and the flicker of the lights. The lightning emitter turns one while it flashes and the shack on a wire rope when it falls, and a trigger moves the sliding pillar.
            FlippingEffects = [13, 16],
            FlippingSlots = [46, 162],
            CarryingSlots = [52],

            // The table of the game ends at 16. 0 to 3 and 14 need an object, which a trigger does not give. 12 and 13 never end: in every frame, 12 empties the hands of Lara and 13 flips the rooms.
            // 16 ends after about 4 seconds, in which it flips the rooms five times, so they are then as they were before the trigger.
            HarmlessFlipEffects = [4, 5, 6, 7, 8, 9, 10, 11, 15, 16],
            NeedsFlipForEffects = true,
            IgnoresTimerOfEffects = true,
            HasFloodSound = false,
            HasPlugins = false,
            HasExtraValue = false,
            HasScriptText = false,
            KeepsTimerOfEffects = false,
            HasSignedTimer = false,
            HasFinishTimer = false,
            NeedsOcbForPickup = false,
            FinishesToNextLevelOnly = true,
            HasFixedLevelOrder = true,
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
            LevelExtension = ".phd",
            HasScriptDirectory = false,
            HasLuaScript = false,
            SoundCatalog = "Sounds.tr1.xml",
            SampleFolder = "TR1"
        },

        Enemies = new()
        {
            UsesMonkeySwings = false,
            UsesJumps = false,
            HasSlopeBoxes = true,
            HasWaterZones = false,
            PicksZoneByKind = false,
            ReadsHumanZone = false,
            FlyersSearchEveryBox = false,
            BoxFlagBlocksFromStart = false,
            RoomLookupHeight = 512,
            RoomLookupHeightOfSwimmers = 0,
            Movements = EnemyMovementTables.OfTr1
        }
    };
}
