using Nickelony.CodeKit.Documents.Views.Docking;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// The file of the named layouts of the user: the layouts the user saved and the name of the layout in force when the studio last closed.
/// The built-in layouts are not in it, because they are made again at every start.
/// </summary>
internal sealed class LayoutsDocument
{
	/// <summary>
	/// Gets or sets the saved layouts and the name in force.
	/// </summary>
	public DockingLayoutStoreState? Store { get; set; }
}
