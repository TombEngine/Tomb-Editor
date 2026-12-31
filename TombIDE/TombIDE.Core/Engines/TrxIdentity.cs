using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// What tells a game apart from the other games that share its engine executable. The three games of the TRX engine run on the same executable, so the files of
/// the project are the only signal.
/// </summary>
/// <param name="GameFolder">The folder below <c>cfg</c> that holds the <c>gameflow.json5</c> of the game (<c>tr2</c>).</param>
/// <param name="GameflowPrefixes">The prefixes of the gameflow file names of older releases (<c>cfg/TR2X_gameflow.json5</c>).</param>
public sealed record TrxIdentity(string GameFolder, IReadOnlyList<string> GameflowPrefixes);
