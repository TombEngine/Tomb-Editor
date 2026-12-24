using Nickelony.Toolkit.Docking;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// The file of the named layouts of the user: the layouts the user saved and the name of the layout the user chose last,
/// which a project with no arrangement of its own starts with.
/// The built-in layouts are not in it, because they are made again at every start.
/// </summary>
internal sealed class LayoutsDocument
{
	/// <summary>
	/// Gets or sets the saved layouts, with the name that was chosen last as the active one.
	/// </summary>
	public DockingLayoutStoreState? Store { get; set; }
}
