#nullable enable

using System.Threading;

namespace TombEditor.Commands.LevelBuild;

/// <summary>
/// The cores of the Level build group: what <c>level.compile</c>, <c>level.compile-log</c> and <c>level.check</c> run for an agent. They never ask and show nothing: a compile that cannot
/// start or that fails answers why as data.
/// </summary>
public interface ILevelBuildServices
{
    /// <summary>
    /// Compiles the level into its game level file with the checks and the steps of Build level of the menu, without its window, and keeps the log for <see cref="ReadLog"/>.
    /// </summary>
    /// <param name="arguments">How many warnings to answer.</param>
    /// <param name="cancellationToken">Stops the compile.</param>
    /// <returns>How the compile ended, with its errors, its first warnings and the numbers of the findings of the level checks.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The warning limit is outside 0 to <see cref="CompileLevelArguments.MaxWarningLimit"/>.</exception>
    CompileLevelResult Compile(CompileLevelArguments arguments, CancellationToken cancellationToken);

    /// <summary>
    /// Compiles the level as <see cref="Compile"/> does and starts the game with it, as Build and play of the menu does. It refuses before the compile when the level has no Lara or the
    /// level settings name no game executable that exists.
    /// </summary>
    /// <param name="arguments">Whether the compile is the fast one of the preview, and how many warnings to answer.</param>
    /// <param name="cancellationToken">Stops the compile.</param>
    /// <returns>The compile and whether the game started.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandRefusedException">The level has no Lara, or the game executable is not set or does not exist.</exception>
    PlayLevelResult Play(PlayLevelArguments arguments, CancellationToken cancellationToken);

    /// <summary>Reads one page of the log of the last compile of <see cref="Compile"/>.</summary>
    /// <param name="arguments">The filters and the page.</param>
    /// <returns>The page; empty, with no compile number, when no compile ran.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The offset is negative, or the limit is outside 1 to <see cref="CompileLogArguments.MaxLimit"/>.</exception>
    CompileLogResult ReadLog(CompileLogArguments arguments);

    /// <summary>Runs level checks and answers one page of their findings.</summary>
    /// <param name="arguments">The checks, the filters and the page.</param>
    /// <returns>The page, with the numbers of findings of each check that ran.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">
    /// A check id is unknown, the room does not exist, the offset is negative, or the limit is outside 1 to <see cref="AnswerPage.MaxLimit"/>.
    /// </exception>
    LevelCheckResult Check(LevelCheckArguments arguments);
}
