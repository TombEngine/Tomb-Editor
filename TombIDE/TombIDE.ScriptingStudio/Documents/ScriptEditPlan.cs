using Nickelony.CodeKit.LanguageFeatures.Editing;
using System;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// An edit of script files that was checked: what it does to the documents, or what is in the way.
/// </summary>
internal sealed class ScriptEditPlan
{
	/// <summary>Gets what is in the way, or <see langword="null"/> when the edit can be made.</summary>
	public StudioScriptEditReport? Refusal { get; init; }

	/// <summary>Gets the changes of the documents, in the order in which they are made. It is empty when everything is as it should be already.</summary>
	public IReadOnlyList<WorkspaceChange> Changes { get; init; } = [];

	/// <summary>Gets the texts that the edit leaves, by the full paths of their files.</summary>
	public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

	/// <summary>Gets the full paths of the files that are new or gone after the edit.</summary>
	public IReadOnlyList<string> MovedFiles { get; init; } = [];

	/// <summary>Gets the files whose text the edit changes as they were before it, by their full paths.</summary>
	public IReadOnlyDictionary<string, FormerScript> FormerScripts { get; init; } = new Dictionary<string, FormerScript>();
}

/// <summary>
/// A script file as it was before an edit.
/// </summary>
/// <param name="Text">Its text.</param>
/// <param name="WrittenAt">
/// When it was written, which tells whether an edit that failed had come to it; <see langword="null"/> when the text had not been saved, so the edit does not save it either.
/// </param>
internal sealed record FormerScript(string Text, DateTime? WrittenAt);
