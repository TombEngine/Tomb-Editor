using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// What a release archive of a project takes from the engine folder. A name that is not listed is not shipped.
/// </summary>
/// <param name="Folders">The folders that are shipped with everything in them.</param>
/// <param name="Files">The files that are shipped, relative to the engine folder.</param>
/// <param name="Globs">The patterns of files in the engine folder itself (<c>*.dll</c>) that are shipped.</param>
/// <param name="EmptySavesFolder">Whether the archive holds an empty <c>saves</c> folder.</param>
public sealed record ReleaseLayout(IReadOnlyList<string> Folders, IReadOnlyList<string> Files, IReadOnlyList<string> Globs, bool EmptySavesFolder = false);
