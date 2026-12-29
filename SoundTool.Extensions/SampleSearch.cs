using System.Collections.Generic;

namespace SoundTool.Extensions;

/// <summary>
/// The sample files that <see cref="ISampleFiles.FindAsync"/> found.
/// </summary>
/// <param name="ReferenceProject">The full path of the level project whose folders were searched.</param>
/// <param name="Folders">
/// The full paths of the folders in the order in which they are searched, with the folders in them. A folder of the project that does not exist is left out, and without any no sample is found.
/// </param>
/// <param name="Files">
/// The full path of the file for each name that was asked for, or <see langword="null"/> when no folder has it. When several folders have a file of that name, it is the one that SoundTool plays.
/// </param>
public sealed record SampleSearch(string ReferenceProject, IReadOnlyList<string> Folders, IReadOnlyDictionary<string, string?> Files);
