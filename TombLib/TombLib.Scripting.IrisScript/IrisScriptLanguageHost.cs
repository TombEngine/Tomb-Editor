using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using TombLib.Scripting.IrisScript.Cleaning;

namespace TombLib.Scripting.IrisScript;

/// <summary>
/// What the application supplies to <see cref="IrisScriptLanguage"/> for the project-wide TRNG diagnostics.
/// </summary>
/// <remarks>
/// Only the diagnostics use it. The folding, outline, link and semantic token features read the texts the editor host reports to the
/// document synchronization target, so they never call the dispatcher.
/// </remarks>
/// <param name="Dispatcher">The dispatcher of the application thread that creates the feature set and runs its events.</param>
/// <param name="GetOpenBuffers">
/// Gets the unsaved text of the open documents, keyed by full path, on the dispatcher thread; the compiler analyzes these instead of
/// the files on disk.
/// </param>
/// <param name="GetFormatOptions">Gets the options of the formatter, or <see langword="null"/> for the defaults.</param>
/// <param name="GetOpenTexts">
/// Gets the text that the editors show for all open documents, keyed by full path, on the dispatcher thread; it tells how an editor decoded
/// a file that equals its text, so the squiggles of a file reopened in another encoding stay on their tokens. <see langword="null"/> assumes
/// the first guess of the editor (UTF-8 for a file that is valid UTF-8 without a byte-order mark).
/// </param>
public sealed record IrisScriptLanguageHost(
	IUiDispatcher Dispatcher,
	Func<IReadOnlyDictionary<string, string>> GetOpenBuffers,
	Func<IrisScriptFormatOptions>? GetFormatOptions = null,
	Func<IReadOnlyDictionary<string, string>>? GetOpenTexts = null);
