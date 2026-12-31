using Nickelony.CodeKit.LanguageFeatures.Editing;

namespace TombLib.Scripting.Lua.Documents;

/// <summary>
/// A language entry that is about to be inserted into a Tomb Engine strings table.
/// </summary>
/// <param name="Edit">The edit that inserts the entry (and the comma after the previous entry).</param>
/// <param name="LineNumber">The one-based line the new entry occupies once the edit is applied.</param>
public sealed record LanguageScriptInsertion(WorkspaceEdit Edit, int LineNumber);
