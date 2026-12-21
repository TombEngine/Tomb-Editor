#nullable enable

using System.Collections.Generic;

namespace SoundTool.ViewModels;

/// <summary>What an addition of sample files to a sound did.</summary>
/// <param name="Added">The file names of the samples that were added, in order.</param>
/// <param name="Skipped">The file names that were not added, because the sound had a sample of that name already or the list named it before.</param>
public sealed record SampleAddition(IReadOnlyList<string> Added, IReadOnlyList<string> Skipped);
