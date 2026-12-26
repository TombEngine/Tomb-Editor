#nullable enable

using System;

namespace TombLib.LevelData.Compilers;

/// <summary>
/// The level file of a classic engine where it differs from the files of the others: how a value is written, not what the engine can do, which is in <see cref="Engines.EngineSpec"/>. The parts that
/// only one file has are in the writer of that file.
/// </summary>
internal sealed record ClassicFileFormat
{
    /// <summary>Gets a value indicating whether the file is that of TRNG: the file of TR4 with a header of TRNG behind it, and with the values that TRNG added in its triggers.</summary>
    public required bool IsTrng { get; init; }

    /// <summary>Gets a value indicating whether the light of a whole room is one gray value, rather than a color of 24 bits.</summary>
    public required bool HasGrayRoomLight { get; init; }

    /// <summary>Gets the highest intensity of a light in a room, where 8191 is an intensity of 1. Most engines read a signed word, so that a higher one turns negative there.</summary>
    public required ushort MaxLightIntensity { get; init; }

    /// <summary>Gets the room flag that stands for quicksand. TR3 has it where the later files have the flag that turns the lens flare off.</summary>
    public required short QuicksandRoomFlag { get; init; }

    /// <summary>Gets a value indicating whether the attributes of a room vertex are the strength of the light effect, with 16 for none, rather than flags that make the vertex move and glow.</summary>
    public required bool HasLightStrengthInRoomVertices { get; init; }

    /// <summary>Gets a value indicating whether a room vertex has a flag that keeps it from moving. The flag is broken in the later engines.</summary>
    public required bool HasNoMovementFlagInRoomVertices { get; init; }

    /// <summary>Gets a value indicating whether a room vertex has a color of 32 bits and a normal, rather than two words for its light.</summary>
    public required bool HasColorInRoomVertices { get; init; }

    /// <summary>Gets a value indicating whether the word that names the box of a sector also holds the footstep sound of the sector, in its low four bits.</summary>
    public required bool SharesBoxWithFootStepSound { get; init; }

    /// <summary>Gets a value indicating whether an overlap of two boxes has flags for a jump and for a monkey swing.</summary>
    public required bool HasOverlapFlags { get; init; }

    /// <summary>
    /// Gets what the second light of a static mesh holds, from the static mesh and its first light. TR2 reads it as a light, TRNG as the OCB, and TR5 does not draw a static mesh without a 1 here. The
    /// other files do not have it, or nothing reads it.
    /// </summary>
    public required Func<StaticInstance, ushort, ushort> SecondStaticMeshLight { get; init; }

    /// <summary>Gets a value indicating whether the entry of a texture also says that it is a triangle, what shape it has, whether a room shows it, its bump mapping level and its size.</summary>
    public required bool HasDetailedTextureInfos { get; init; }

    /// <summary>Gets a value indicating whether two more bytes follow the entry of a texture.</summary>
    public required bool HasWordAfterTextureInfos { get; init; }

    /// <summary>Gets a value indicating whether the engine moves the corners of a texture by its shape when it loads the level, so that the compiler moves them back in a texture that has padding.</summary>
    public required bool CompensatesTextureAdjustment { get; init; }

    /// <summary>Gets a value indicating whether the corners of a texture are half a pixel up and to the left, rather than moved into the texture where it has no padding.</summary>
    public required bool HasHalfPixelTextureCorners { get; init; }

    /// <summary>Gets the number that the rows of the light map start with, from bright to dark: the first row of TR1 is as dark as the second one of the other files.</summary>
    public required int LightMapOffset { get; init; }

    /// <summary>Gets the bit depth of the texture pages that TRX shows from this file. Pages of another depth travel beside the file. The files of the engines that TRX does not extend have the default here.</summary>
    public required TrxTextureBitDepth TrxPageBitDepth { get; init; }

    /// <summary>Gets a value indicating whether the texture of a sprite holds how far the sprite reaches from its center. The later files hold its place on the page there a second time.</summary>
    public required bool StoresSpriteAlignment { get; init; }

    /// <summary>Gets a value indicating whether the color of a moveable has red and blue the other way round.</summary>
    public required bool SwapsMoveableColor { get; init; }

    /// <summary>Gets a value indicating whether a textured face of a mesh has one more word, for its shine and transparency. The files without it hold the colored faces of a mesh behind the textured ones.</summary>
    public required bool HasMeshFaceEffects { get; init; }

    /// <summary>Gets a value indicating whether the flags of a static mesh are those of the wad. Otherwise they say which of its two boxes are empty.</summary>
    public required bool CopiesStaticMeshFlags { get; init; }

    /// <summary>
    /// Gets a value indicating whether a key frame says how many rotations follow and has two words for each of them, so that no animation says how long its key frames are. In the other files a rotation
    /// about one axis has one word, and the key frames of an animation are filled up to the longest one.
    /// </summary>
    public required bool HasLooseKeyFrames { get; init; }

    /// <summary>Gets a value indicating whether the rotation of a key frame about one axis has 4096 steps instead of 1024.</summary>
    public required bool HasFineKeyFrameRotations { get; init; }

    /// <summary>Gets a value indicating whether an animation has a sideways speed and acceleration.</summary>
    public required bool HasLateralSpeed { get; init; }

    /// <summary>Gets a value indicating whether the data of TRX follows the level of the game that it extends. The sounds are there, so the lists of the level itself stay empty.</summary>
    public required bool HasTrxData { get; init; }

    /// <summary>Gets a value indicating whether the size of the demo data stands before the sounds. TRNG reads the size of its sound map there.</summary>
    public required bool HasDemoDataSize { get; init; }

    /// <summary>Gets a value indicating whether a sound has a range and a pitch, and one byte for its volume and its chance each, instead of a word for these two only.</summary>
    public required bool HasSoundRanges { get; init; }

    /// <summary>Gets a value indicating whether the loop behaviour of a sound has the codes of TR1, which order it differently.</summary>
    public required bool HasTr1LoopCodes { get; init; }

    /// <summary>Gets a value indicating whether a list follows the sounds that names the place of each sample in MAIN.SFX. TR4 and TR5 read the list and do nothing with it.</summary>
    public required bool HasSampleIndices { get; init; }

    /// <summary>Gets how the samples are written.</summary>
    public required ClassicSampleLayout Samples { get; init; }

    /// <summary>Gets the file that an engine reads.</summary>
    /// <param name="version">The engine.</param>
    /// <returns>The file; that of TR4 for Tomb Engine, which has a compiler of its own and asks only where the room statistics measure its rooms as those of a classic level.</returns>
    public static ClassicFileFormat Of(TRVersion.Game version) => version switch
    {
        TRVersion.Game.TR1 => s_tr1,
        TRVersion.Game.TR1X => s_tr1X,
        TRVersion.Game.TR2 => s_tr2,
        TRVersion.Game.TR2X => s_tr2X,
        TRVersion.Game.TR3 => s_tr3,
        TRVersion.Game.TR3X => s_tr3X,
        TRVersion.Game.TRNG or TRVersion.Game.TRNGCE => s_trng,
        TRVersion.Game.TR5 => s_tr5,
        _ => s_tr4
    };

    private static readonly ClassicFileFormat s_tr1 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = true,
        MaxLightIntensity = (ushort)short.MaxValue,
        QuicksandRoomFlag = 0x0080,
        HasLightStrengthInRoomVertices = false,
        HasNoMovementFlagInRoomVertices = false,
        HasColorInRoomVertices = false,
        SharesBoxWithFootStepSound = false,
        HasOverlapFlags = false,
        SecondStaticMeshLight = static (_, _) => 0,
        HasDetailedTextureInfos = false,
        HasWordAfterTextureInfos = false,
        CompensatesTextureAdjustment = false,
        HasHalfPixelTextureCorners = false,
        LightMapOffset = 1,
        TrxPageBitDepth = TrxTextureBitDepth.Bit8,
        StoresSpriteAlignment = true,
        SwapsMoveableColor = false,
        HasMeshFaceEffects = false,
        CopiesStaticMeshFlags = false,
        HasLooseKeyFrames = true,
        HasFineKeyFrameRotations = false,
        HasLateralSpeed = false,
        HasTrxData = false,
        HasDemoDataSize = false,
        HasSoundRanges = false,
        HasTr1LoopCodes = true,
        HasSampleIndices = false,
        Samples = ClassicSampleLayout.OneBlock
    };

    private static readonly ClassicFileFormat s_tr1X = s_tr1 with
    {
        HasTrxData = true
    };

    private static readonly ClassicFileFormat s_tr2 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = true,
        MaxLightIntensity = (ushort)short.MaxValue,
        QuicksandRoomFlag = 0x0080,
        HasLightStrengthInRoomVertices = true,
        HasNoMovementFlagInRoomVertices = true,
        HasColorInRoomVertices = false,
        SharesBoxWithFootStepSound = false,
        HasOverlapFlags = false,
        SecondStaticMeshLight = static (_, light) => light,
        HasDetailedTextureInfos = false,
        HasWordAfterTextureInfos = false,
        CompensatesTextureAdjustment = false,
        HasHalfPixelTextureCorners = false,
        LightMapOffset = 0,
        TrxPageBitDepth = TrxTextureBitDepth.Bit16,
        StoresSpriteAlignment = true,
        SwapsMoveableColor = false,
        HasMeshFaceEffects = false,
        CopiesStaticMeshFlags = false,
        HasLooseKeyFrames = false,
        HasFineKeyFrameRotations = false,
        HasLateralSpeed = false,
        HasTrxData = false,
        HasDemoDataSize = false,
        HasSoundRanges = false,
        HasTr1LoopCodes = false,
        HasSampleIndices = true,
        Samples = ClassicSampleLayout.InMainSfx
    };

    private static readonly ClassicFileFormat s_tr2X = s_tr2 with
    {
        HasTrxData = true
    };

    private static readonly ClassicFileFormat s_tr3 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = true,
        MaxLightIntensity = ushort.MaxValue,
        QuicksandRoomFlag = 0x0080,
        HasLightStrengthInRoomVertices = false,
        HasNoMovementFlagInRoomVertices = true,
        HasColorInRoomVertices = false,
        SharesBoxWithFootStepSound = true,
        HasOverlapFlags = false,
        SecondStaticMeshLight = static (_, _) => 0,
        HasDetailedTextureInfos = false,
        HasWordAfterTextureInfos = false,
        CompensatesTextureAdjustment = false,
        HasHalfPixelTextureCorners = true,
        LightMapOffset = 0,
        TrxPageBitDepth = TrxTextureBitDepth.Bit16,
        StoresSpriteAlignment = true,
        SwapsMoveableColor = true,
        HasMeshFaceEffects = false,
        CopiesStaticMeshFlags = false,
        HasLooseKeyFrames = false,
        HasFineKeyFrameRotations = false,
        HasLateralSpeed = false,
        HasTrxData = false,
        HasDemoDataSize = false,
        HasSoundRanges = true,
        HasTr1LoopCodes = false,
        HasSampleIndices = true,
        Samples = ClassicSampleLayout.InMainSfx
    };

    private static readonly ClassicFileFormat s_tr3X = s_tr3 with
    {
        HasTrxData = true
    };

    private static readonly ClassicFileFormat s_tr4 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = false,
        MaxLightIntensity = (ushort)short.MaxValue,
        QuicksandRoomFlag = 0x0004,
        HasLightStrengthInRoomVertices = false,
        HasNoMovementFlagInRoomVertices = false,
        HasColorInRoomVertices = false,
        SharesBoxWithFootStepSound = true,
        HasOverlapFlags = true,
        SecondStaticMeshLight = static (_, _) => 0,
        HasDetailedTextureInfos = true,
        HasWordAfterTextureInfos = false,
        CompensatesTextureAdjustment = true,
        HasHalfPixelTextureCorners = false,
        LightMapOffset = 0,
        TrxPageBitDepth = TrxTextureBitDepth.Default,
        StoresSpriteAlignment = false,
        SwapsMoveableColor = true,
        HasMeshFaceEffects = true,
        CopiesStaticMeshFlags = true,
        HasLooseKeyFrames = false,
        HasFineKeyFrameRotations = true,
        HasLateralSpeed = true,
        HasTrxData = false,
        HasDemoDataSize = true,
        HasSoundRanges = true,
        HasTr1LoopCodes = false,
        HasSampleIndices = true,
        Samples = ClassicSampleLayout.Waves
    };

    private static readonly ClassicFileFormat s_trng = s_tr4 with
    {
        IsTrng = true,
        SecondStaticMeshLight = static (instance, _) => (ushort)instance.Ocb
    };

    private static readonly ClassicFileFormat s_tr5 = new()
    {
        IsTrng = false,
        HasGrayRoomLight = false,
        MaxLightIntensity = ushort.MaxValue,
        QuicksandRoomFlag = 0x0004,
        HasLightStrengthInRoomVertices = false,
        HasNoMovementFlagInRoomVertices = false,
        HasColorInRoomVertices = true,
        SharesBoxWithFootStepSound = true,
        HasOverlapFlags = true,
        SecondStaticMeshLight = static (_, _) => 1,
        HasDetailedTextureInfos = true,
        HasWordAfterTextureInfos = true,
        CompensatesTextureAdjustment = true,
        HasHalfPixelTextureCorners = false,
        LightMapOffset = 0,
        TrxPageBitDepth = TrxTextureBitDepth.Default,
        StoresSpriteAlignment = false,
        SwapsMoveableColor = true,
        HasMeshFaceEffects = true,
        CopiesStaticMeshFlags = true,
        HasLooseKeyFrames = false,
        HasFineKeyFrameRotations = true,
        HasLateralSpeed = true,
        HasTrxData = false,
        HasDemoDataSize = true,
        HasSoundRanges = true,
        HasTr1LoopCodes = false,
        HasSampleIndices = true,
        Samples = ClassicSampleLayout.CompressedWaves
    };
}
