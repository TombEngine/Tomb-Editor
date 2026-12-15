using System;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Scripting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Languages;

/// <summary>
/// What a language module may register with, for one opened project (plan 2.5).
/// </summary>
/// <remarks>
/// The context carries the workspace (the folders, never a game version) and the places a module contributes to. It carries no engine profile
/// id: a module cannot branch on the engine (T33). Services a module needs later come from <see cref="Services"/>; the services that depend on
/// the documents are resolved there, never in the constructor of the module, because the documents depend on the module registry.
/// </remarks>
/// <param name="Workspace">The workspace of the project.</param>
/// <param name="Bindings">The bindings of the language in the profile, in profile order.</param>
/// <param name="Commands">The command catalog: a module registers its commands with a handle (the lifetime is the project).</param>
/// <param name="Settings">The settings registry: a module declares its settings page.</param>
/// <param name="StatusBar">The status bar: a module registers its segments.</param>
/// <param name="Panes">The dock: a module adds its own panes (phase 5 review #8).</param>
/// <param name="Editors">The custom editors: a module registers the factory of each custom editor its language names (phase 5 review #5).</param>
/// <param name="EditorMenus">The context menu of the text editors: a module adds the commands of its language (plan T47e).</param>
/// <param name="Services">The services of the project scope.</param>
internal sealed record StudioModuleContext(
	ScriptWorkspace Workspace,
	IReadOnlyList<ActiveBinding> Bindings,
	CommandHost Commands,
	ISettingsRegistry Settings,
	StatusBarService StatusBar,
	IStudioPaneRegistry Panes,
	StudioEditorRegistry Editors,
	IStudioEditorMenus EditorMenus,
	IServiceProvider Services);
