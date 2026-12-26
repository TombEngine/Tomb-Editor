using System;
using System.Diagnostics;
using System.Threading;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;

namespace TombEditor.LevelBuild;

/// <summary>Compiles a level for its engine.</summary>
internal static class LevelCompilation
{
    /// <summary>Compiles a level with the compiler of its game version and reports the time that it took.</summary>
    /// <param name="level">The level.</param>
    /// <param name="path">The full path of the file to write.</param>
    /// <param name="progress">Gets the steps and the warnings of the compiler.</param>
    /// <param name="cancellation">Stops the compiler between its steps.</param>
    /// <returns>The numbers that the compiler gave.</returns>
    public static CompilerStatistics Compile(Level level, string path, IProgressReporter progress, CancellationToken cancellation)
    {
        LevelCompiler compiler = level.Settings.GameVersion != TRVersion.Game.TombEngine
            ? new LevelCompilerClassicTR(level, path, progress)
            : new LevelCompilerTombEngine(level, path, progress);

        var watch = Stopwatch.StartNew();
        CompilerStatistics statistics = compiler.CompileLevel(cancellation);

        progress.ReportProgress(100, $"\nElapsed time: {Describe(watch.Elapsed)}");
        return statistics;
    }

    /// <summary>Describes a duration with the units that matter for its length.</summary>
    /// <param name="duration">The duration.</param>
    internal static string Describe(TimeSpan duration)
    {
        duration = TimeSpan.FromMilliseconds(Math.Round(duration.TotalMilliseconds));

        return duration switch
        {
            { TotalSeconds: < 1 } => $"{duration.Milliseconds} ms",
            { TotalMinutes: < 1 } => $"{duration.Seconds} s {duration.Milliseconds} ms",
            { TotalHours: < 1 } => $"{duration.Minutes} min {duration.Seconds} s",
            _ => $"{(long)duration.TotalHours} h {duration.Minutes} min {duration.Seconds} s"
        };
    }
}
