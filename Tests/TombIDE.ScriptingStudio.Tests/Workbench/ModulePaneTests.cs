using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Docking;
using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
using Nickelony.Toolkit.Commands;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Tests.Languages;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The panes of the language modules (phase 5 review #8): a module adds a pane through its context, by side, and the pane has a command.
/// </summary>
[TestClass]
public class ModulePaneTests
{
	[TestMethod]
	public void AModule_CanAddAPane_ThatShowsInTheDockAndHasACommand_AndLeavesWithTheModule() => WpfTestHost.RunAsync(async () =>
	{
		IDisposable? registration = null;
		var module = new PaneModule("lua", context => registration = context.Panes.Register(new StudioPaneDefinition("luaServer", "Lua Server", static () => new TextBox { Text = "state" }) { Side = DockedPanelSide.Bottom }));

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => LanguageModuleTests.ServeModules(services, TestProfiles.TwoLuaBindings, module));

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsNotNull(registration);
		Assert.IsTrue(dock.Presenter.IsPanelVisible("luaServer"), "The module activates after the window is built, so the pane is added to the live dock.");
		Assert.IsTrue(commands.CanRun("view.pane.luaServer"));

		// The command hides and shows it, and the pane that it shows takes the focus, as the panes of the studio do.
		_ = await commands.RunAsync(new CommandRunRequest("view.pane.luaServer"));
		Assert.IsFalse(dock.Presenter.IsPanelVisible("luaServer"));

		_ = await commands.RunAsync(new CommandRunRequest("view.pane.luaServer"));
		WpfTestHost.Flush();

		LayoutAnchorable pane = dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(static candidate => candidate.ContentId == "luaServer");

		Assert.IsTrue(pane.IsSelected && pane.IsActive, "The pane of a module that the command showed is the active one.");
		Assert.IsTrue(((UIElement)pane.Content).IsKeyboardFocusWithin, "The keyboard focus is inside it.");

		_ = await commands.RunAsync(new CommandRunRequest("view.pane.luaServer"));
		Assert.IsFalse(dock.Presenter.IsPanelVisible("luaServer"));

		registration.Dispose();
		Assert.IsFalse(commands.CanRun("view.pane.luaServer"), "The command goes with the registration.");

		// An id of the studio, or one that is taken, is refused.
		var host = studio.Services.GetRequiredService<IStudioPaneRegistry>();

		Assert.ThrowsException<InvalidOperationException>(() => host.Register(new StudioPaneDefinition(StudioPaneIds.Problems, "x", static () => new TextBlock())));
	});

	[TestMethod]
	public void AModulePane_CanBePlacedBesideAPane_AlsoWhenTheUserPutTheAnchorInAPaneGroup() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;
		var registry = studio.Services.GetRequiredService<IStudioPaneRegistry>();

		// The user's arrangement: the pane of the problems list is wrapped in a pane group (what dragging one pane beside another makes).
		var problems = (LayoutAnchorable)dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(static candidate => candidate.ContentId == StudioPaneIds.Problems);
		var pane = (LayoutAnchorablePane)problems.Parent;
		ILayoutContainer parent = pane.Parent;
		var group = new LayoutAnchorablePaneGroup { Orientation = System.Windows.Controls.Orientation.Vertical };

		parent.ReplaceChild(pane, group);
		group.Children.Add(pane);

		var before = dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Select(static candidate => candidate.ContentId).ToList();

		_ = registry.Register(new StudioPaneDefinition("luaServer", "Lua Server", static () => new TextBlock { Text = "state" })
		{
			AnchorId = StudioPaneIds.Problems,
			Relation = DockedPanelRelationKind.Below
		});

		var after = dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Select(static candidate => candidate.ContentId).ToList();

		CollectionAssert.AreEquivalent(before.Append("luaServer").ToList(), after, "Every pane of the studio is still in the layout (the placement did not delete the anchor or its neighbours).");
		Assert.IsTrue(dock.Presenter.IsPanelVisible("luaServer"));
		Assert.IsTrue(dock.Presenter.IsPanelVisible(StudioPaneIds.Problems));

		var placed = (LayoutAnchorable)dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(static candidate => candidate.ContentId == "luaServer");

		Assert.AreNotSame(problems.Parent, placed.Parent, "Below the anchor is a pane of its own, not a tab of the anchor's pane.");
	});

	[TestMethod]
	public void AModulePane_WithAnAnchorThatIsNotInTheLayout_StandsOnItsSide() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

		_ = studio.Services.GetRequiredService<IStudioPaneRegistry>().Register(new StudioPaneDefinition("lonely", "Lonely", static () => new TextBlock())
		{
			AnchorId = "nothing",
			Side = DockedPanelSide.Left
		});

		Assert.IsTrue(dock.Presenter.IsPanelVisible("lonely"));
	});

	private sealed class PaneModule(string id, Action<StudioModuleContext> register) : IStudioLanguageModule
	{
		private readonly FakeLanguageModule _inner = new(id);

		public TombLib.Scripting.Languages.ScriptLanguageId LanguageId => _inner.LanguageId;

		public TombLib.Scripting.Languages.IScriptLanguage Language => _inner.Language;

		public IDisposable Register(StudioModuleContext context)
		{
			register(context);

			return _inner.Register(context);
		}

		public IDisposable Activate(ActiveBinding binding)
			=> _inner.Activate(binding);
	}
}
