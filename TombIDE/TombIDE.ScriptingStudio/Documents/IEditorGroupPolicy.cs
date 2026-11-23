using Nickelony.CodeKit.Documents.Views.Layout;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Decides which editor group a file opens in when the caller names none: the code group, never the reference group. The reference group
/// service implements it and sets itself on the <see cref="DocumentSession"/>.
/// </summary>
internal interface IEditorGroupPolicy
{
	/// <summary>
	/// Gets the group that every "open file" path targets by default.
	/// </summary>
	EditorGroup CodeGroup { get; }
}
