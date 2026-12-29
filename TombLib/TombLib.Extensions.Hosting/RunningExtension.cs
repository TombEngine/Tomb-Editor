using System.Collections.Generic;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// An extension that was started.
/// </summary>
/// <param name="Manifest">What its description file says.</param>
/// <param name="Folder">The full path of its folder.</param>
/// <param name="Commands">The commands that it added, in its order.</param>
/// <param name="Options">The options that it added, in its order.</param>
public sealed record RunningExtension(ExtensionManifest Manifest, string Folder, IReadOnlyList<ExtensionCommand> Commands, IReadOnlyList<ExtensionOption> Options)
{
    /// <summary>Gets what keeps its options when they are not stored (<see cref="FoundExtension.IsForThisRun"/>), or <see langword="null"/> when the settings of the program keep them.</summary>
    public RunSettings? RunSettings { get; init; }

    /// <summary>Gets what the extension shares with others, or <see langword="null"/> when it shares nothing.</summary>
    public ExtensionShare? Share { get; init; }
}
