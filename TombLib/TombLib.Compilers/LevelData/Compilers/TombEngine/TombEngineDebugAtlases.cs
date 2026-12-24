#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TombEngine;

/// <summary>Saves the atlases of a level as pictures into the folder <c>OutputDebug</c>, for a look at them. Only debug builds do this.</summary>
internal static class TombEngineDebugAtlases
{
    private const string FolderName = "OutputDebug";

    /// <summary>Saves the atlases.</summary>
    /// <param name="manager">The texture packer, after its textures are on the atlases.</param>
    [Conditional("DEBUG")]
    public static void Save(TombEngineTexInfoManager manager)
    {
        try
        {
            Directory.CreateDirectory(FolderName);

            Save("RoomsAtlas", manager.RoomsAtlas);
            Save("MoveablesAtlas", manager.MoveablesAtlas);
            Save("StaticsAtlas", manager.StaticsAtlas);
            Save("AnimatedAtlas", manager.AnimatedAtlas);
        }
        catch (Exception)
        {
            // The pictures are only an extra, so a folder that cannot be written does not stop the build of the level.
        }
    }

    private static void Save(string name, IReadOnlyList<TombEngineAtlas> atlases)
    {
        for (int i = 0; i < atlases.Count; i++)
        {
            string path = Path.Combine(FolderName, name + i);

            atlases[i].ColorMap.SaveToFile(path + ".png");
            atlases[i].NormalMap?.SaveToFile(path + "_N.png");
            atlases[i].ORSHMap?.SaveToFile(path + "_AOS.png");
            atlases[i].EmissiveMap?.SaveToFile(path + "_E.png");
        }
    }
}
