using System;
using System.Collections.Generic;
using System.IO;
using TombLib.LevelData;

namespace TombEditor.LevelBuild;

/// <summary>Fills in what a level needs to be compiled and does not have.</summary>
internal static class BuildPreparation
{
    /// <summary>Fills in the default sound catalog, the sounds, the stock samples and the executable path of the Tomb Engine, each where it is missing.</summary>
    /// <param name="settings">The settings to fill in: those of the level, or a copy of them that the caller applies afterwards.</param>
    /// <param name="level">The level, whose rooms tell which sounds are used.</param>
    /// <returns>What was filled in, a line for the user each.</returns>
    public static IReadOnlyList<string> FillIn(LevelSettings settings, Level level)
    {
        List<string> lines = [];

        if (settings.SoundCatalogs.Count == 0 && settings.LoadDefaultSoundCatalog())
            lines.Add("Default sound catalog was preloaded automatically.");

        if (settings.SelectedSounds.Count == 0 && settings.AutoAssignSoundsIfNoSelection)
        {
            UsedSounds.AddDetected(settings, level);
            lines.Add((lines.Count == 0 ? "Sounds" : "Also sounds") + " were auto-assigned because none were selected.");
        }

        if (AddStockSamples(settings))
            lines.Add((lines.Count == 0 ? "Stock samples" : "Also stock samples") + " were assigned because some samples were missing.");

        if (settings.ConvertLegacyTombEngineExecutablePath())
            lines.Add((lines.Count == 0 ? "Executable path" : "Also executable path") + " was upgraded to new TEN directory structure.");

        return lines;
    }

    /// <summary>Adds the folder of the samples that come with the editor when samples are missing and the folder has all of them.</summary>
    /// <param name="settings">The settings to fill in.</param>
    /// <returns>Whether the folder was added.</returns>
    internal static bool AddStockSamples(LevelSettings settings)
    {
        if (settings.Engine.Files.SampleFolder is not { } folder)
            return false;

        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Samples", folder);

        if (settings.AllSoundSamplesAvailable || !Directory.Exists(path))
            return false;

        settings.WadSoundPaths.Add(new WadSoundPath(settings.MakeRelative(path, VariableType.EditorDirectory)));

        if (settings.AllSoundSamplesAvailable)
            return true;

        settings.WadSoundPaths.RemoveAt(settings.WadSoundPaths.Count - 1);
        return false;
    }
}
