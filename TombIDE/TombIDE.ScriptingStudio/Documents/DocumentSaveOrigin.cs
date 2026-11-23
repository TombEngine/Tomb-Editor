namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Who wrote a file: the studio records the origin of every save (plan T36) so that build on save runs only after a save the user asked for.
/// </summary>
internal enum DocumentSaveOrigin
{
	/// <summary>The user saved: Save, Save All, or a save answered from a prompt.</summary>
	User,

	/// <summary>The autosaver saved after a delay or when the window lost the focus.</summary>
	Autosave,

	/// <summary>An automation wrote the file: a script request of ProjectMaster, or the commit of an edit to a file that no tab shows.</summary>
	Automation
}
