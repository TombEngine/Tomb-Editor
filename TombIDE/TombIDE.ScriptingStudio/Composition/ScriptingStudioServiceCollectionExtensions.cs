#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.KeyBindings;
using NLog.Extensions.Logging;
using System;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.ClassicScript;
using TombIDE.ScriptingStudio.Controls;
using TombIDE.ScriptingStudio.DocumentOutline;
using TombIDE.ScriptingStudio.FileExplorer;
using TombIDE.ScriptingStudio.FindAndReplace;
using TombIDE.ScriptingStudio.Host;
using TombIDE.ScriptingStudio.Lua;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Shell;
using TombIDE.ScriptingStudio.TextEditing;
using TombIDE.ScriptingStudio.UI;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workspace;
using TombIDE.ScriptingStudio.WorkspaceProfile;
using TombIDE.Shared.Messaging;
using TombIDE.Shared.Messaging.Scripting;
using TombIDE.Shared.SharedClasses;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Diagnostics;
using TombLib.Scripting.ClassicScript.Hover;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.Navigation;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Signatures;
using TombLib.Scripting.ClassicScript.Syntaxes;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.GameFlowScript.Completion;
using TombLib.Scripting.GameFlowScript.Hover;
using TombLib.Scripting.GameFlowScript.Navigation;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.TRX;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Hover;
using TombLib.Scripting.TRX.Navigation;
using TombLib.Scripting.TRX.Services;
using TombLib.Scripting.UI.Editing;
using TombLib.Scripting.UI.Editors;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// Registers the services needed to host the active ScriptingStudio shell path.
/// </summary>
public static partial class ScriptingStudioServiceCollectionExtensions
{
	public static IServiceCollection AddScriptingStudioHostComposition(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		// Route Microsoft.Extensions.Logging (used by the Nickelony language server packages) into the app's NLog targets.
		services.AddLogging(builder => builder.AddNLog());

		// FromCurrent refuses a thread-pool thread, and a DI scope can resolve on any thread, so the
		// UI-thread dispatcher is captured here once, on the thread that composes the host.
		UiDispatcher uiDispatcher = UiDispatcher.FromCurrent();

		services.AddSingleton<IMessenger>(_ => new WeakReferenceMessenger());
		services.AddTransient<IUiDispatcherService>(_ => SynchronizationContextUiDispatcherService.FromCurrentContext());
		services.AddSingleton(CreateDefaultCommandCatalog);
		services.AddSingleton<StudioStatusStripContributionService>();
		services.AddTransient<IScriptingStudioShellFactory, ScriptingStudioShellFactory>();
		services.AddScoped<IDocumentFileSystem>(_ => new RecycleBinWorkspaceFileSystem(new LocalDocumentFileSystem()));
		services.AddScoped<IDocumentStore>(sp =>
			new DocumentStore(sp.GetRequiredService<IDocumentFileSystem>()));
		services.AddScoped<IDocumentViewCoordinator>(sp =>
		{
			// The manager consumes an asynchronous dispatch seam: every view access is awaited through
			// this delegate. The host dispatcher executes the action synchronously on the UI context,
			// so completing the task immediately preserves the previous semantics; the manager never
			// depends on the task being incomplete.
			return new DocumentViewCoordinator(
				sp.GetRequiredService<IDocumentStore>(),
				uiDispatcher);
		});

		AddClassicScriptServices(services);
		AddGameFlowServices(services);
		AddTrxServices(services);
		AddLuaServices(services);

		AddScriptingStudioShellServices(services);

		return services;
	}

	private static KeyBindingCatalog CreateDefaultCommandCatalog(IServiceProvider _)
	{
		var descriptors = new KeyBindingDescriptor[]
		{
			new(UICommandIds.Get(UICommand.NewFile), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.N, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.Save), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.S, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.SaveAll), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.S, KeyModifiers.Control | KeyModifiers.Shift)),
			new(UICommandIds.Get(UICommand.Build), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.F9, KeyModifiers.None)),
			new(UICommandIds.Get(UICommand.Exit), KeyBindingRemappingPolicy.HostReserved,
				new KeyStroke(KeyCode.F4, KeyModifiers.Alt)),
			new(UICommandIds.Get(UICommand.Undo), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Z, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.Redo), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Y, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.Cut), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.X, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.Copy), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.C, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.Paste), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.V, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.Find), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.F, KeyModifiers.Control),
				new KeyStroke(KeyCode.H, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.SelectAll), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.A, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.Reindent), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.R, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.TrimWhiteSpace), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.R, KeyModifiers.Control | KeyModifiers.Shift)),
			new(UICommandIds.Get(UICommand.ToggleComment), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Slash, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.CommentOut), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.C, KeyModifiers.Control | KeyModifiers.Shift)),
			new(UICommandIds.Get(UICommand.Uncomment), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.U, KeyModifiers.Control | KeyModifiers.Shift)),
			new(UICommandIds.Get(UICommand.ToggleBookmark), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.B, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.PrevBookmark), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Comma, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.NextBookmark), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Period, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.ClearBookmarks), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.B, KeyModifiers.Control | KeyModifiers.Shift)),
			new(UICommandIds.Get(UICommand.PrevSection), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Left, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.NextSection), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Right, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.ClearString), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Delete, KeyModifiers.None)),
			new(UICommandIds.Get(UICommand.RemoveLastString), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Delete, KeyModifiers.Control)),
			new(UICommandIds.Get(UICommand.NavigateBack), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Left, KeyModifiers.Alt)),
			new(UICommandIds.Get(UICommand.NavigateForward), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.Right, KeyModifiers.Alt)),
			new(UICommandIds.Get(UICommand.GoToDefinition), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.F12, KeyModifiers.None)),
			new(UICommandIds.Get(UICommand.FindReferences), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.F12, KeyModifiers.Shift)),
			new(UICommandIds.Get(UICommand.RenameSymbol), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.F2, KeyModifiers.None)),
			new(UICommandIds.Get(UICommand.TypeFirstAvailableId), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.F1, KeyModifiers.None)),
			new(UICommandIds.Get(UICommand.NewFileAtCaret), KeyBindingRemappingPolicy.Remappable,
				new KeyStroke(KeyCode.F5, KeyModifiers.Control))
		};

		return new KeyBindingCatalog(descriptors);
	}
}
