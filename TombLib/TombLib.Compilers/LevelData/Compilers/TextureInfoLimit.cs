#nullable enable

using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Compilers;

/// <summary>The warning about a classic level with more texture infos than the faces of its rooms can name.</summary>
internal static class TextureInfoLimit
{
    /// <summary>Tells what happens to a level with many texture infos, and what the builder can do.</summary>
    /// <param name="engine">The engine of the level.</param>
    /// <param name="count">The number of texture infos that the level has.</param>
    /// <param name="limit">The most texture infos that the engine takes.</param>
    /// <returns>A text, or <see langword="null"/> when the engine has room for them.</returns>
    public static string? Warning(EngineSpec engine, int count, int limit)
    {
        if (count <= limit)
            return null;

        string more = engine.Textures.MoreTextureInfosNote is string note ? " " + note : string.Empty;

        return $"Level has {count} texture infos, but {engine.Name} has room for {limit}. Some faces, above all those of rooms, may show wrong textures. " +
            $"Cut the textures into fewer different areas, or use fewer objects and animated textures.{more}";
    }
}
