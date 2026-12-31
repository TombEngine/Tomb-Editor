using System.IO;
using TestSupport;

namespace TombEditor.Tests.Characterization;

/// <summary>Where the goldens and the fixtures of the TombEditor characterization tests live: in the source tree, so a regenerated file is the one to commit.</summary>
internal static class CharacterizationPaths
{
    /// <summary>Gets the folder of the characterization tests.</summary>
    public static string Root { get; } = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Characterization");

    /// <summary>Gets the folder of the goldens.</summary>
    public static string Goldens { get; } = Path.Combine(Root, "Goldens");

    /// <summary>Gets the folder of the goldens of the commands.</summary>
    public static string CommandGoldens { get; } = Path.Combine(Goldens, "Commands");

    /// <summary>Gets the folder of the goldens of the undo round trips.</summary>
    public static string UndoGoldens { get; } = Path.Combine(Goldens, "Undo");

    /// <summary>Gets the folder of the hotkey fixtures.</summary>
    public static string HotkeyFixtures { get; } = Path.Combine(Root, "HotkeyFixtures");

    /// <summary>Reads a golden or a fixture, with normalized line endings.</summary>
    /// <param name="path">The path of the file.</param>
    public static string Read(string path)
        => File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n') + "\n";
}
