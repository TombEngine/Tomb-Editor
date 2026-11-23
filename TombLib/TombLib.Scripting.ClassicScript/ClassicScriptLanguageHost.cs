using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using TombLib.Scripting.ClassicScript.Cleaning;

namespace TombLib.Scripting.ClassicScript;

/// <summary>
/// What the application supplies to <see cref="ClassicScriptLanguage"/> for the project-wide TRNG diagnostics.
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
public sealed record ClassicScriptLanguageHost(IUiDispatcher Dispatcher, Func<IReadOnlyDictionary<string, string>> GetOpenBuffers, Func<ClassicScriptFormatOptions>? GetFormatOptions = null);
