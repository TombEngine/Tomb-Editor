using System;

namespace TombIDE.ScriptingStudio.Languages.IrisScript;

/// <summary>
/// The timing of the report of the open documents to the IrisScript language service, for a test that needs another delay than the studio.
/// </summary>
/// <param name="SettleDelay">How long the text of a document must rest before the language service reads it again.</param>
internal sealed record IrisScriptSyncOptions(TimeSpan SettleDelay);
