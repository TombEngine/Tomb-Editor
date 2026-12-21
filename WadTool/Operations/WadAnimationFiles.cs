#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombLib.Wad.AnimationFiles;
using TombLib.Workbench.AgentBridge;

namespace WadTool.Operations;

/// <summary>
/// Reads the animation files that the animation editor imports, without the file dialog, the settings window and the picker of the animation: the core of the animation import commands.
/// </summary>
internal static class WadAnimationFiles
{
    /// <summary>Reads the animations of a file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="preset">The animation preset of the 3D importer for a model file, or <see langword="null"/> for the default.</param>
    /// <param name="lastUsedPreset">The name of the animation preset that the user used last.</param>
    /// <param name="index">The index that the imported animation will have in its moveable, which the next animations of a TRW file are relative to.</param>
    /// <returns>The animations of the file.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The path is not a full path to a file that exists.</exception>
    /// <exception cref="ArgumentException">The format of the file or the preset is not valid.</exception>
    /// <exception cref="InvalidOperationException">The file could not be read, or it has no animation.</exception>
    public static AnimationFileContents Read(string? path, string? preset, string? lastUsedPreset, int index)
    {
        string fullPath = AgentFilePaths.RequireExistingFile(path, "animation file");
        var format = AnimationFile.GetFormat(fullPath);

        // The model files go through the 3D importer, which has the same limits as for meshes.
        if (format == AnimationFileFormat.Model)
            WadMeshFiles.RequireAnsiPath(fullPath);

        var settings = WadMeshFiles.GetAnimationSettings(preset, lastUsedPreset);

        try
        {
            return AnimationFile.Read(fullPath, settings, index);
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or ArgumentException))
        {
            throw new InvalidOperationException("The animation file could not be read: " + exception.Message, exception);
        }
    }
}
