using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// The executable of an engine: its file names, and where in the engine folder it can lie.
/// </summary>
/// <param name="Names">
/// The file names in priority order: the current name first, then the names of older releases. Several engines can have the same name; the
/// <paramref name="CompanionFile"/> or the project files tell them apart.
/// </param>
/// <param name="Platform">
/// The folders for 32-bit and 64-bit executables, relative to the engine folder, or <see langword="null"/> when the executable is in the engine folder itself.
/// </param>
/// <param name="CompanionFile">
/// A file next to the executable that only this engine has, or <see langword="null"/>. Of two engines with the same executable name, the one whose companion file
/// exists is the one that is installed.
/// </param>
/// <param name="Extends">
/// The id of an engine with the same executable that this engine is built on, or <see langword="null"/>. An install of this engine may keep the companion file of
/// that engine beside its own, so when the companion files of both exist, this engine is the one that is installed.
/// </param>
public sealed record ExecutableRules(IReadOnlyList<string> Names, PlatformFolders? Platform = null, string? CompanionFile = null, string? Extends = null);

/// <summary>
/// The folders of an engine executable per platform, relative to the engine folder.
/// </summary>
/// <param name="X64">The folder of the 64-bit executable.</param>
/// <param name="X86">The folder of the 32-bit executable.</param>
public sealed record PlatformFolders(string X64, string X86);
