using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Wad;

namespace TestSupport;

/// <summary>
/// Compiles a level with the level compiler of its game version, the way the editor's build does, into a game folder in the temporary folder, and keeps the
/// file and the warnings. The compiler is handed to a callback before it is disposed, so a test can read its intermediate lists.
/// </summary>
/// <remarks>
/// What the compilers need from a game folder: nothing has to exist. The classic compiler looks for <c>Tomb_NextGeneration.dll</c> next to the game
/// executable for a TRNG level (without it, it warns and assumes TRNG 1.3.0.6), and reads the font, sky and TR5 extra textures from the level settings
/// (empty paths: the textures embedded in TombLib). The TombEngine compiler reads the version of the game executable (without it, it warns) and copies
/// the node scripts of the editor catalogs into <c>Scripts/Engine/NodeCatalogs</c> of the game folder. Both look for sound samples in the sound paths of
/// the level settings (here only <c>Sound/Samples</c> of the game folder). The folder is deleted after the compile.
/// <para>
/// A compile sets the working folder of the whole process to the temporary folder (a Debug build of the compilers writes diagnostic files there), so
/// tests that compile must not run in parallel with each other or with tests that use the working folder; their classes are marked
/// <c>[DoNotParallelize]</c>.
/// </para>
/// </remarks>
public sealed class CompiledLevel
{
    private CompiledLevel(byte[] file, IReadOnlyList<string> warnings, string state)
    {
        File = file;
        Warnings = warnings;
        State = state;
    }

    /// <summary>Gets the bytes of the compiled level file.</summary>
    public byte[] File { get; }

    /// <summary>Gets the warnings the compiler reported, in their order, with the path of the game folder replaced by <c>&lt;game&gt;</c>.</summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>Gets the text that the callback made of the compiler before it was disposed.</summary>
    public string State { get; }

    /// <summary>Compiles a level and keeps the file, the warnings and what <paramref name="describe"/> reads from the compiler.</summary>
    /// <param name="level">The level, with its wads and textures in memory.</param>
    /// <param name="describe">Reads the compiler after the compile, before it is disposed.</param>
    /// <param name="fillGameFolder">Puts files into the game folder (its path is the argument) before the compile, or <see langword="null"/>.</param>
    public static CompiledLevel Compile(Level level, Func<LevelCompiler, string> describe, Action<string>? fillGameFolder = null)
    {
        string root = Path.Combine(Path.GetTempPath(), "te-compiled-" + Guid.NewGuid().ToString("N"));
        string game = Path.Combine(root, "Game");
        string destination = Path.Combine(game, "data", "level.out");
        string previousDirectory = Directory.GetCurrentDirectory();
        var reporter = new CollectingProgressReporter();

        level.Settings.LevelFilePath = Path.Combine(root, "Project", "level.prj2");
        level.Settings.GameDirectory = game;
        level.Settings.GameExecutableFilePath = Path.Combine(game, "game.exe");
        level.Settings.WadSoundPaths = [new WadSoundPath(Path.Combine(game, "Sound", "Samples"))];

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? game);
            fillGameFolder?.Invoke(game);

            // A Debug build of the compilers writes diagnostic files (Portals.txt, OutputDebug) to the working folder; keep them in the game folder.
            Directory.SetCurrentDirectory(root);

            string state;

            using (LevelCompiler compiler = level.IsTombEngine
                ? new LevelCompilerTombEngine(level, destination, reporter)
                : new LevelCompilerClassicTR(level, destination, reporter))
            {
                compiler.CompileLevel(CancellationToken.None);
                state = describe(compiler);
            }

            var warnings = reporter.Warnings.Select(warning => warning.Replace(game, "<game>", StringComparison.Ordinal)).ToList();
            return new CompiledLevel(System.IO.File.ReadAllBytes(destination), warnings, state);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);

            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
