using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.Toolkit.LocalPaths;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.State;
using TombLib.Workbench.DependencyInjection;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The documents slice of the composition root: the document store, the editor layout and the editors of one opened project.
/// </summary>
public static class StudioDocumentsServiceCollectionExtensions
{
	/// <summary>
	/// Registers, per project scope, the document identity policy, the navigation history, the editor theme, the questions about unsaved text and the
	/// <c>DocumentSession</c> that owns the store, the coordinator, the layout, the tab closer, the undo histories and the workspace edit applier.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the workspace slice (the editors locate their resources through it) and the workbench services (the message box of the questions).
	/// The session is disposed with the scope, after the window that shows its tabs. It also replaces the sink of the automation slice.
	/// </remarks>
	public static IServiceCollection AddStudioDocuments(this IServiceCollection services)
	{
		// One policy serves the store, the layout, the history and the editors, so the comparison of paths cannot drift between them.
		services.AddScoped<DocumentIdentityPolicy>();

		// The bookmarks of every file of the project live in one state file (a renamed file takes its bookmarks along, the Explorer sees to that).
		services.AddScoped<IBookmarkStore>(static provider => new BookmarkWorkspaceStore(provider.GetRequiredService<ProjectStateService>().Store, logger: provider.GetRequiredService<ILoggerFactory>().CreateLogger<BookmarkWorkspaceStore>()));
		services.AddScoped(static provider => new NavigationHistory(new NavigationHistoryOptions { IdentityPolicy = provider.GetRequiredService<DocumentIdentityPolicy>() }));

		services.AddScoped<EditorThemeService>();
		services.AddScoped<EditorSettingsService>();
		services.AddScoped<EditorPreviewFactory>();
		services.AddScoped<OptionsService>();
		services.AddScoped<DocumentPrompts>();
		services.AddScoped<NewFileFormatPolicy>();
		services.AddScoped<DocumentCloseConfirmation>();
		services.AddScoped<DocumentSession>();
		services.AddScoped<StudioEditorRegistry>();
		services.AddScoped<DocumentEncodingService>();

		// The commands that save, close and arrange the tabs, and the keys they declare up front (the key catalog is fixed when the key bindings are
		// first created). The File menu comes before Edit and View: the menu order is the order of the first registration.
		services.TryAddSingleton<IFileShell, WindowsFileShell>();
		services.TryAddSingleton<IDocumentFileSystem, LocalDocumentFileSystem>();
		services.TryAddSingleton<IRecycleBin, WindowsRecycleBin>();
		services.TryAddSingleton<IFileDialogs, WindowsFileDialogs>();
		services.AddScoped<NewFileService>();

		// The backups of the old studio are offered once, before the session of the project is restored (the main script opens after the question).
		services.AddScoped<IStudioStartupStep, LegacyBackupRestore>();
		services.AddScoped<FileCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<FileCommands>());
		services.AddScoped<TabCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<TabCommands>());
		services.AddKeyBindingContributor<TabKeyBindings>();

		// View Code and View Designer: the way between the two views of a file that has a designer.
		services.AddKeyBindingContributor<DesignerKeyBindings>();
		services.AddScoped<DesignerCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<DesignerCommands>());

		// The Edit and Document menus, then Options (the menu order is the order of the first registration: File, Edit, Document, Options, View).
		services.AddScoped<EditCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<EditCommands>());
		services.AddScoped<OptionsCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<OptionsCommands>());
		services.AddKeyBindingContributor<CoreKeyBindings>();

		// TombIDE cannot close while a document has unsaved text that the user did not decide about.
		services.AddScoped<DocumentExitParticipant>();
		services.AddScoped<IStudioCloseParticipant>(static provider => provider.GetRequiredService<DocumentExitParticipant>());
		services.AddScoped<IStudioUnsavedWorkSource>(static provider => provider.GetRequiredService<DocumentExitParticipant>());

		// The files of the script folder are followed on disk: documents reload, a conflict asks, and the listeners of the language modules are told what changed.
		services.TryAddSingleton(StudioDocumentOptions.Default);
		services.AddScoped<DocumentReloadService>();

		// The script files as the host sees them; the reload service tells them what changed on the disk.
		services.AddScoped<ScriptEditing>();
		services.AddScoped<IStudioStopStep>(static provider => provider.GetRequiredService<ScriptEditing>());
		services.AddScoped<ScriptReviewing>();
		services.AddScoped<IStudioStopStep>(static provider => provider.GetRequiredService<ScriptReviewing>());
		services.AddScoped<StudioScripts>();
		services.AddScoped<IProjectFilesListener>(static provider => provider.GetRequiredService<StudioScripts>());

		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<DocumentReloadService>());
		services.AddScoped<IStudioStopStep>(static provider => provider.GetRequiredService<DocumentReloadService>());

		// The script requests change files through the applier of the session; the automation slice registered a sink that refuses every edit.
		services.Replace(ServiceDescriptor.Scoped<IWorkspaceEditSink, DocumentEditSink>());

		return services;
	}
}
