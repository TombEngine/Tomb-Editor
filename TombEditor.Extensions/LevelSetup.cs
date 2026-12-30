using System.Collections.Generic;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// The settings of the level, as in the level settings window. In what was read (<see cref="LevelContent.Setup"/>), a value that the engine of the level has no use for is <see langword="null"/>. In a change (<see cref="ChangeSetup"/>),
/// <see langword="null"/> leaves the value as it is.
/// </summary>
/// <remarks>
/// The files that the level uses are in <see cref="LevelContent.Files"/>.
/// </remarks>
public sealed record LevelSetup
{
    /// <summary>
    /// Gets the name of the engine, as in <see cref="LevelContent.Engine"/>. With another engine, <see cref="GameLevelFile"/> gets the extension of its level files unless the change names one, and nothing else is converted: the objects,
    /// the wads and the path of the game stay, and settings that the new engine does not use wait in the level. In an engine whose objects have script numbers, they get them.
    /// </summary>
    public string? Engine { get; init; }

    /// <summary>Gets the folder of the game.</summary>
    public LevelPath? GameDirectory { get; init; }

    /// <summary>Gets the program that starts the game.</summary>
    public LevelPath? GameExecutable { get; init; }

    /// <summary>Gets the file that a build writes.</summary>
    public LevelPath? GameLevelFile { get; init; }

    /// <summary>Gets the folder of the scripts, for an engine whose levels name it.</summary>
    public LevelPath? ScriptDirectory { get; init; }

    /// <summary>Gets the Lua script of the level.</summary>
    public LevelPath? LuaScript { get; init; }

    /// <summary>Gets the picture of the font, with an empty text for the one of the editor.</summary>
    public LevelPath? Font { get; init; }

    /// <summary>Gets the picture of the sky, with an empty text for the one of the editor.</summary>
    public LevelPath? Sky { get; init; }

    /// <summary>Gets the picture with the extra sprites, with an empty text for the one of the editor.</summary>
    public LevelPath? ExtraSprites { get; init; }

    /// <summary>Gets the folders with the samples of the sounds, which are searched in this order, for an engine that does not take them from one file of its own.</summary>
    public IReadOnlyList<LevelPath>? SampleFolders { get; init; }

    /// <summary>Gets the numbers of the sounds that a build puts into the level.</summary>
    public IReadOnlyList<int>? IncludedSounds { get; init; }

    /// <summary>Gets whether a build finds the sounds itself when <see cref="IncludedSounds"/> is empty.</summary>
    public bool? FindsSounds { get; init; }

    /// <summary>Gets the static meshes that a build melts into the rooms.</summary>
    public IReadOnlyList<MergedStatic>? MergedStatics { get; init; }

    /// <summary>Gets the ambient light of new rooms: red, green and blue, each from 0 to 2, where 1 is the normal brightness.</summary>
    public Vector3? AmbientLight { get; init; }

    /// <summary>Gets the quality of the lights that have none of their own, which is not <see cref="LevelLightQuality.Default"/>.</summary>
    public LevelLightQuality? LightQuality { get; init; }

    /// <summary>Gets the space around each texture in pixels, from 0 to 128.</summary>
    public int? TexturePadding { get; init; }

    /// <summary>Gets whether a build leaves out the objects of the wads that the level does not use.</summary>
    public bool? RemovesUnusedObjects { get; init; }

    /// <summary>Gets the rate that a build brings all samples to: 11025, 22050, 44100 or 48000, or 0 to leave them as they are.</summary>
    public int? SampleRate { get; init; }

    /// <summary>Gets whether the game can be started quickly for a test.</summary>
    public bool? QuickStart { get; init; }

    /// <summary>Gets whether faces can have the additional blend modes.</summary>
    public bool? ExtraBlendModes { get; init; }

    /// <summary>Gets whether rooms can have the additional reverbs.</summary>
    public bool? ExtraReverbs { get; init; }

    /// <summary>Gets whether the textures are packed as tightly as possible, also into the pages of the objects.</summary>
    public bool? PacksTexturesTightly { get; init; }

    /// <summary>Gets whether equal floor data is stored once.</summary>
    public bool? PacksFloorDataTightly { get; init; }

    /// <summary>Gets whether the light of the rooms has 32 bits.</summary>
    public bool? Has32BitLight { get; init; }

    /// <summary>Gets whether textures with 16 bits are dithered.</summary>
    public bool? DithersTextures { get; init; }

    /// <summary>Gets whether the textures are compressed.</summary>
    public bool? CompressesTextures { get; init; }

    /// <summary>Gets whether textures of objects and imported geometries that show a frame of an animated texture are animated too.</summary>
    public bool? RemapsAnimatedTextures { get; init; }

    /// <summary>Gets whether rooms with portals in the floor or the ceiling get low numbers in the compiled level (<see cref="LevelContent.CompiledRooms"/>).</summary>
    public bool? SortsRooms { get; init; }

    /// <summary>Gets what Lara wears.</summary>
    public LevelLaraType? LaraType { get; init; }

    /// <summary>Gets the weather of the level.</summary>
    public LevelWeather? Weather { get; init; }

    /// <summary>Gets the color depth of the textures.</summary>
    public LevelTextureDepth? TextureDepth { get; init; }

    /// <summary>Gets whether flyby cameras are converted to cinematic frames.</summary>
    public bool? ConvertsFlybys { get; init; }

    /// <summary>Gets whether flipped rooms have groups that flip on their own.</summary>
    public bool? HasFlipGroups { get; init; }

    /// <summary>Gets what Lara can reach, which the editor judges the level by.</summary>
    public LevelMovement? Movement { get; init; }

    /// <summary>
    /// Gets whether the level is marked for square floors and ceilings only. The editor keeps the mark and does nothing with it: it is for extensions that make or check terrain.
    /// </summary>
    public bool? OnlySquareSurfaces { get; init; }
}

/// <summary>
/// A path as the level stores it.
/// </summary>
/// <param name="Text">The path, which can begin with a variable as in the level settings window, such as <c>$(LevelDirectory)</c> or <c>$(GameDirectory)</c>, so that it goes along with the level.</param>
public sealed record LevelPath(string Text)
{
    /// <summary>Gets the full path that the text means now, or <see langword="null"/> when it means none. A change does not look at it.</summary>
    public string? FullPath { get; init; }
}

/// <summary>
/// A static mesh that a build melts into the rooms.
/// </summary>
/// <param name="Slot">The number of its slot.</param>
public sealed record MergedStatic(uint Slot)
{
    /// <summary>Gets whether its shades make the vertices move or glow.</summary>
    public bool ShadesAreEffects { get; init; }

    /// <summary>Gets whether its color tints the ambient light of the room.</summary>
    public bool TintsAmbientLight { get; init; }

    /// <summary>Gets whether its own shades are left out.</summary>
    public bool ClearsShades { get; init; }
}

/// <summary>
/// What Lara can reach. A new one has the values of the engines. Heights are in units, 256 for a click, and gaps in sectors. A height is at most 8192 and a gap at most 8.
/// </summary>
public sealed record LevelMovement
{
    /// <summary>Gets the highest step that Lara walks up, at least 1.</summary>
    public int StepHeight { get; init; } = 384;

    /// <summary>Gets the highest ledge that Lara climbs from a stand, not below <see cref="StepHeight"/>.</summary>
    public int ClimbHeight { get; init; } = 1792;

    /// <summary>Gets the lowest space that Lara crawls through, not above <see cref="Headroom"/>.</summary>
    public int CrawlHeight { get; init; } = 400;

    /// <summary>Gets the lowest space that Lara stands in, at least 1.</summary>
    public int Headroom { get; init; } = 762;

    /// <summary>Gets the lowest space that Lara swims through, at least 1.</summary>
    public int SwimHeight { get; init; } = 256;

    /// <summary>Gets the deepest fall without harm.</summary>
    public int SafeDropHeight { get; init; } = 2560;

    /// <summary>Gets the highest edge above the water that Lara climbs out to.</summary>
    public int WaterExitHeight { get; init; } = 511;

    /// <summary>Gets the longest gap that Lara lands across, not above <see cref="GrabGap"/>.</summary>
    public float LandingGap { get; init; } = 2;

    /// <summary>Gets the longest gap whose far edge Lara grabs.</summary>
    public float GrabGap { get; init; } = 3;

    /// <summary>Gets how much higher the floor can be that Lara lands on, not above <see cref="JumpGrabRise"/>.</summary>
    public int JumpLandingRise { get; init; } = 256;

    /// <summary>Gets how much higher the edge can be that Lara grabs after a jump.</summary>
    public int JumpGrabRise { get; init; } = 1024;

    /// <summary>Gets how far from a rope an edge can be that Lara reaches when she swings on the rope and jumps off.</summary>
    public float RopeGap { get; init; } = 4;

    /// <summary>Gets how far from a pole an edge can be that Lara reaches when she jumps off the pole.</summary>
    public float PoleGap { get; init; } = 2;

    /// <summary>Gets whether Lara crawls, or <see langword="null"/> for what is usual in the engine.</summary>
    public bool? CanCrawl { get; init; }
}

/// <summary>
/// What Lara wears in a level of Tomb Raider Chronicles.
/// </summary>
public enum LevelLaraType
{
    /// <summary>The usual clothes.</summary>
    Normal,

    /// <summary>The catsuit.</summary>
    Catsuit,

    /// <summary>The diving suit.</summary>
    Divesuit,

    /// <summary>Lara is not seen.</summary>
    Invisible
}

/// <summary>
/// The weather of a level of Tomb Raider Chronicles.
/// </summary>
public enum LevelWeather
{
    /// <summary>None.</summary>
    Normal,

    /// <summary>Rain.</summary>
    Rain,

    /// <summary>Snow.</summary>
    Snow
}

/// <summary>
/// The color depth of the textures of a level.
/// </summary>
public enum LevelTextureDepth
{
    /// <summary>What is usual in the engine.</summary>
    Default,

    /// <summary>A palette with 8 bits.</summary>
    Bit8,

    /// <summary>16 bits.</summary>
    Bit16,

    /// <summary>32 bits.</summary>
    Bit32
}

/// <summary>
/// Changes the settings of the level. An edit can have one of them, and its other changes are checked with the settings before it.
/// </summary>
/// <param name="Setup">The settings that change. A setting that the engine has no use for is refused.</param>
/// <example>
/// Loosens the packing of the textures:
/// <code>
/// await edits.ApplyAsync(new LevelEdit("More space around textures", [new ChangeSetup(new LevelSetup { TexturePadding = 16 })]));
/// </code>
/// </example>
public sealed record ChangeSetup(LevelSetup Setup) : LevelChange;
