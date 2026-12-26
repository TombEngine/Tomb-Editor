#nullable enable

using TombLib.LevelData;
using TombLib.Services;
using TombLib.WPF.Services;

namespace WadTool.Services;

/// <summary>Asks for the Tomb Editor project to load as the reference level: the question of the main window and of the sound preview of the animation editor.</summary>
public static class ReferenceLevelPrompt
{
    /// <summary>Asks for a project file.</summary>
    /// <param name="owner">The owner of the dialog.</param>
    /// <returns>The file, or <see langword="null"/> when the user cancels.</returns>
    public static string? Browse(IWindowOwner owner)
    {
        string? path = LevelFileDialog.BrowseFile(owner, null, null, "Open Tomb Editor reference level", LevelSettings.FileFormatsLevel, null, false);

        return string.IsNullOrEmpty(path) ? null : path;
    }

    /// <summary>Asks for a project file and loads it as the reference level, which is remembered for the next start.</summary>
    /// <param name="referenceLevel">The reference level service, which loads the project.</param>
    /// <param name="owner">The owner of the dialog.</param>
    /// <returns><see langword="true"/> when a project was loaded; <see langword="false"/> when the user canceled.</returns>
    /// <exception cref="System.Exception">The project could not be read; the reference level stays as it was.</exception>
    public static bool BrowseAndLoad(IReferenceLevelService referenceLevel, IWindowOwner owner)
    {
        if (Browse(owner) is not { } path)
            return false;

        referenceLevel.Load(path);

        return true;
    }
}
