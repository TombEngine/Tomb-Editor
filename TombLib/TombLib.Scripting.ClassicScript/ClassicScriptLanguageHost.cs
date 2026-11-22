using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;

namespace TombLib.Scripting.ClassicScript;

/// <summary>
/// What the application supplies to <see cref="ClassicScriptLanguage"/> for the project-wide TRNG diagnostics.
/// </summary>
/// <param name="Dispatcher">The dispatcher of the application thread that creates the feature set and runs its events.</param>
/// <param name="GetOpenBuffers">
/// Gets the unsaved text of the open documents, keyed by full path, on the dispatcher thread; the compiler analyzes these instead of
/// the files on disk.
/// </param>
public sealed record ClassicScriptLanguageHost(IUiDispatcher Dispatcher, Func<IReadOnlyDictionary<string, string>> GetOpenBuffers);
