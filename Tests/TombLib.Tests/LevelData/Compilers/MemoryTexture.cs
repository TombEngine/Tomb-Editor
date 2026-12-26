using TombLib.LevelData;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>A level texture whose picture lives in memory; its path names no file, as the compilers see a texture whose file was loaded.</summary>
internal sealed class MemoryTexture : LevelTexture
{
    public MemoryTexture(LevelSettings settings, string path, ImageC image)
        : base(settings, path)
    {
        image.FileName = path;
        Image = image;
        LoadException = null;
    }
}
