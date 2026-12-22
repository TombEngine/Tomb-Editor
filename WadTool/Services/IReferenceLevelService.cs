#nullable enable

using System;
using TombLib.LevelData;

namespace WadTool.Services;

/// <summary>
/// The reference level: a Tomb Editor project whose sounds the editors play and whose rooms the animation editor shows. There is one for the program, whatever wads are open, and the
/// configuration remembers its project, which is loaded again at the next start.
/// </summary>
/// <remarks>A change of the level is announced with <see cref="ReferenceLevelChangedMessage"/>.</remarks>
public interface IReferenceLevelService
{
    /// <summary>Gets the reference level, or <see langword="null"/> when none is loaded.</summary>
    Level? Level { get; }

    /// <summary>Loads a project as the reference level, without its textures and wads, and remembers it as the project to load at the next start.</summary>
    /// <param name="path">The full path of the project file.</param>
    /// <returns>The level.</returns>
    /// <exception cref="Exception">The project could not be read; the reference level and the remembered project stay as they were.</exception>
    Level Load(string path);

    /// <summary>Loads the project that the configuration remembers, when there is one and its file exists.</summary>
    /// <returns><see langword="true"/> when the project was loaded; <see langword="false"/> when there was nothing to load.</returns>
    /// <exception cref="Exception">The project could not be read.</exception>
    bool LoadRememberedProject();

    /// <summary>Unloads the reference level and forgets its project, so the next start loads none.</summary>
    void Unload();
}
