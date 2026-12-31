using Microsoft.Extensions.DependencyInjection;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The order of the startup and stop steps: it is the stage of each step and then the registration order, and it is pinned here so
/// moving an <c>Add...</c> call cannot reorder the restore of a project.
/// </summary>
[TestClass]
public class StepOrderTests
{
	[TestMethod]
	public void TheStartupSteps_RunStageByStage_InTheOrderTheRestoreNeeds() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(show: false);

		string[] order = [.. StudioSteps.Order(studio.Services.GetServices<IStudioStartupStep>()).Select(static step => step.GetType().Name)];

		string[] expected =
		[
			// Load: the settings, the legacy backups and the named layouts are read before anything is shown.
			"SettingsLoadStep", "LegacyBackupRestore", "NamedLayoutLoadStep",
			// Services: what the commands lean on.
			"DocumentReloadService", "IndentationService", "ReferenceDescriptionService", "CatalogDefinitionStep", "NavigationService", "ReferenceGroupService", "ShellPaletteLink",
			// Commands: the menus in the order of the first registration.
			"FileCommands", "TabCommands", "DesignerCommands", "EditCommands", "OptionsCommands", "IndentationCommands", "SavePassService", "EditorFeatureCommands", "ProblemsCommands", "ScriptCatalogCommands", "StudioPaletteModes", "BuildCommands", "ExplorerCommands", "OutlineCommands", "FindWidgetHosting", "SearchCommands", "ReferencesCommands", "NavigationCommands", "StudioPlaces", "ViewCommands", "LayoutCommands", "EditorViewCommands",
			// The commands of the agent bridge, which the controller lists when it starts with the modules.
			"AgentCommands", "AgentFileCommands", "AgentCheckCommand", "AgentApiCommands",
			// Window, then the modules (their menus come after the core menus), then the restore, then the drafts.
			"WorkbenchStartup", "PaneCommands", "PartCommands",
			"BuildOnSaveService", "HoverActionShortcuts",
			"LanguageActivationStep", "HelpCommands", "ExtensionPanes", "AgentBridgeController",
			"SessionPersistence",
			"DocumentDraftService", "DocumentAutosaveService"
		];

		CollectionAssert.AreEqual(expected, order, string.Join(", ", order));
	});

	[TestMethod]
	public void TheStopSteps_RunStageByStage() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(show: false);

		string[] order = [.. StudioSteps.Order(studio.Services.GetServices<IStudioStopStep>()).Select(static step => step.GetType().Name)];

		CollectionAssert.AreEqual(new[] { "ScriptReviewing", "ScriptEditing", "DocumentReloadService", "ProblemsCommands", "ExtensionPanes", "AgentBridgeController", "ExplorerStopStep", "SessionPersistence", "DocumentDraftService" }, order);
	});

	[TestMethod]
	public void AStepOfALaterStage_NeverRunsBeforeOneOfAnEarlierStage_WhateverTheRegistrationOrder()
	{
		IStudioStartupStep[] steps = [new FakeStep(StudioStage.Session), new FakeStep(StudioStage.Load), new FakeStep(StudioStage.Window), new FakeStep(StudioStage.Load)];

		StudioStage[] order = [.. StudioSteps.Order(steps).Select(static step => step.Stage)];

		CollectionAssert.AreEqual(new[] { StudioStage.Load, StudioStage.Load, StudioStage.Window, StudioStage.Session }, order);
	}

	private sealed class FakeStep(StudioStage stage) : IStudioStartupStep
	{
		public StudioStage Stage => stage;

		public Task StartAsync(CancellationToken cancellationToken)
			=> Task.CompletedTask;
	}
}
