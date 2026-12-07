using Nickelony.Toolkit.QuickPick;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The one Quick Pick of the title bar: the modes of the shell and the modes of the Scripting Studio of the project in front are composed into one list, the empty prefix follows the page, the
/// commands of the shell and of the studio are one list, and the projects left <c>#</c>, which is the symbols of the project. The providers are called directly; the controller needs a UI thread.
/// </summary>
[TestClass]
public class CommandCenterCompositionTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts([new EmptySessionPageFactory(), new TestPageFactory(ShellPageIds.Script), new TestPageFactory(ShellPageIds.Plugins)]);

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private static string PrefixOf(QuickPickMode mode)
		=> mode.Prefix ?? mode.Provider.Prefix;

	private static IQuickPickProvider ProviderAt(IReadOnlyList<QuickPickMode> modes, string prefix)
		=> modes.Single(mode => PrefixOf(mode) == prefix).Provider;

	private IReadOnlyList<QuickPickMode> Compose()
		=> _parts.TitleBar.CommandCenter.ComposeModes();

	private static Task<IReadOnlyList<QuickPickItem>> ListAsync(IQuickPickProvider provider)
		=> provider.GetItemsAsync(new QuickPickRequest(string.Empty, []));

	private static QuickPickMode StudioMode(string prefix, params string[] keys)
		=> new(new RecordingProvider(prefix, keys), prefix);

	// The modes that the Scripting Studio offers: files, commands, the symbols of the editor and of the project, go to line.
	private static IReadOnlyList<QuickPickMode> StudioModes()
		=> [StudioMode(string.Empty, "file:Gameflow.lua"), StudioMode(">", "studio.save"), StudioMode("@", "symbol:Start"), StudioMode(":", "line"), StudioMode("#", "workspace:Start"), StudioMode("%", "catalog:ADD")];

	private async Task<(ProjectSessionViewModel Session, FakeStudio Studio)> OpenWithStudioAsync(string name = "Verdant Temple")
	{
		_parts.Studios.Configure = static studio => studio.QuickPickModes = StudioModes();

		ProjectSessionViewModel session = await _parts.OpenAsync(name, EngineIds.Ten);

		return (session, _parts.Studios.Studios[name]);
	}

	[TestMethod]
	public void WithNoProjectTheModesAreTheShellsOwn()
	{
		string[] prefixes = [.. Compose().Select(PrefixOf)];

		CollectionAssert.AreEqual(new[] { string.Empty, ">", "project " }, prefixes);
		Assert.IsInstanceOfType(ProviderAt(Compose(), string.Empty), typeof(ShellGoToQuickPickProvider));
	}

	[TestMethod]
	public async Task OnAnotherPageTheEmptyPrefixListsThePagesAndTheFilesAreOnePrefixAway()
	{
		await OpenWithStudioAsync();

		IReadOnlyList<QuickPickMode> modes = Compose();

		Assert.IsInstanceOfType(ProviderAt(modes, string.Empty), typeof(ShellGoToQuickPickProvider), "The Level Manager is in front: the empty prefix lists pages.");
		Assert.IsInstanceOfType(ProviderAt(modes, "file "), typeof(StudioQuickPickProvider), "The files of the studio stay reachable.");
		CollectionAssert.DoesNotContain(modes.Select(PrefixOf).ToArray(), "page ", "The empty prefix is the pages already.");
	}

	[TestMethod]
	public async Task OnTheScriptPageTheEmptyPrefixListsTheFilesAndThePagesAreOnePrefixAway()
	{
		(ProjectSessionViewModel session, _) = await OpenWithStudioAsync();

		_ = session.NavigateTo(ShellPageIds.Script);

		IReadOnlyList<QuickPickMode> modes = Compose();
		IReadOnlyList<QuickPickItem> files = await ListAsync(ProviderAt(modes, string.Empty));
		IReadOnlyList<QuickPickItem> pages = await ListAsync(ProviderAt(modes, "page "));

		CollectionAssert.AreEqual(new[] { "file:Gameflow.lua" }, files.Select(static item => item.Key).ToArray());
		CollectionAssert.Contains(pages.Select(static item => item.Key).ToArray(), "page:" + ShellPageIds.Plugins);
		CollectionAssert.DoesNotContain(modes.Select(PrefixOf).ToArray(), "file ");
	}

	[TestMethod]
	public async Task TheStudioModesKeepTheirVsCodePrefixesAndTheProjectsLeaveTheHash()
	{
		await OpenWithStudioAsync();

		string[] prefixes = [.. Compose().Select(PrefixOf)];

		foreach (string prefix in new[] { "@", ":", "#", "%", ">", "project " })
			CollectionAssert.Contains(prefixes, prefix);

		Assert.AreEqual(prefixes.Length, prefixes.Distinct(StringComparer.Ordinal).Count(), "No two modes share a prefix.");
		Assert.IsInstanceOfType(ProviderAt(Compose(), "#"), typeof(StudioQuickPickProvider), "The hash is the symbols of the project.");
		Assert.IsInstanceOfType(ProviderAt(Compose(), "project "), typeof(ProjectsQuickPickProvider));
	}

	[TestMethod]
	public async Task TheCommandsModeLeavesOutTheStudioCommandThatTheShellOffersUnderItsOwnKey()
	{
		_parts.Studios.Configure = static studio => studio.QuickPickModes = [StudioMode(">", "studio.save", "options.keyboardShortcuts")];

		_ = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		IReadOnlyList<QuickPickItem> items = await ListAsync(ProviderAt(Compose(), ">"));

		Assert.IsTrue(items.Any(static item => item.Key == "studio.save"), "The other commands of the studio stay.");
		Assert.IsFalse(items.Any(static item => item.Key == "options.keyboardShortcuts"), "The shell's Keyboard Shortcuts is the one row of that name.");
		Assert.IsTrue(items.Any(static item => item.Key == ShellCommandIds.ShowShortcuts), "The shell's row is there.");
	}

	[TestMethod]
	public async Task TheCommandsModeListsTheCommandsOfTheShellAndOfTheStudioAndEachIsAcceptedByItsOwner()
	{
		(_, FakeStudio studio) = await OpenWithStudioAsync();

		IQuickPickProvider commands = ProviderAt(Compose(), ">");
		IReadOnlyList<QuickPickItem> items = await ListAsync(commands);

		Assert.AreEqual(_parts.Shell.Commands.Commands.Count + 1, items.Count);
		Assert.IsTrue(items.Any(static item => item.Key == "studio.save"));
		Assert.IsTrue(items.Any(static item => item.Key == ShellCommandIds.NewProject));

		await commands.AcceptAsync(new QuickPickAcceptRequest(items.Single(static item => item.Key == "studio.save"), string.Empty));

		CollectionAssert.AreEqual(new[] { "studio.save" }, ((RecordingProvider)((StudioModeOf(studio, ">")).Provider)).Accepted.ToArray());
	}

	[TestMethod]
	public async Task AcceptingAnItemOfAStudioModeBringsTheScriptPageToTheFrontFirst()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenWithStudioAsync();
		IQuickPickProvider symbols = ProviderAt(Compose(), "#");
		IReadOnlyList<QuickPickItem> items = await ListAsync(symbols);
		string? pageWhenAccepted = null;

		((RecordingProvider)StudioModeOf(studio, "#").Provider).OnAccept = () => pageWhenAccepted = session.Navigation.Current?.PageId;

		Assert.AreNotEqual(ShellPageIds.Script, session.Navigation.Current?.PageId);

		await symbols.AcceptAsync(new QuickPickAcceptRequest(items[0], string.Empty));

		Assert.AreEqual(ShellPageIds.Script, pageWhenAccepted, "The page is in front before the studio goes to the symbol, so the place that it reports is recorded.");
		Assert.AreEqual(ShellPageIds.Script, session.Navigation.Current?.PageId);

		int entries = session.Navigation.Entries.Count;

		await symbols.AcceptAsync(new QuickPickAcceptRequest(items[0], string.Empty));

		Assert.AreEqual(entries, session.Navigation.Entries.Count, "The page that is in front is not entered again.");
	}

	[TestMethod]
	public async Task TheModesFollowTheSessionInFront()
	{
		(_, _) = await OpenWithStudioAsync("Verdant Temple");

		_parts.Studios.Configure = null;

		await _parts.OpenAsync("Plain Project", EngineIds.Trng);

		CollectionAssert.AreEqual(new[] { string.Empty, ">", "project " }, Compose().Select(PrefixOf).ToArray(), "A project with no studio has the modes of the shell only.");

		_parts.Shell.SwitchTo(_parts.Shell.Sessions.Single(static session => session.Name == "Verdant Temple"));

		CollectionAssert.Contains(Compose().Select(PrefixOf).ToArray(), "@");
	}

	[TestMethod]
	public void TheMouseButtonsAreTheShellsBackAndForwardNextToTheKeys()
	{
		CollectionAssert.AreEqual(new[] { "Alt+Left", "MouseBack" }, ShellShortcuts.GetDefaults(ShellCommandIds.NavigateBack).ToArray());
		CollectionAssert.AreEqual(new[] { "Alt+Right", "MouseForward" }, ShellShortcuts.GetDefaults(ShellCommandIds.NavigateForward).ToArray());
		Assert.AreEqual(0, ShellShortcuts.FindConflicts().Count);
	}

	private QuickPickMode StudioModeOf(FakeStudio studio, string prefix)
		=> studio.QuickPickModes.Single(mode => PrefixOf(mode) == prefix);

	// A provider that lists the keys it was given and records what it accepts.
	private sealed class RecordingProvider(string prefix, string[] keys) : IQuickPickProvider
	{
		public List<string> Accepted { get; } = [];

		public Action? OnAccept { get; set; }

		public string Prefix => prefix;

		public string Name => "Recording " + prefix;

		public string Placeholder => "Type";

		public Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult<IReadOnlyList<QuickPickItem>>([.. keys.Select(static key => new QuickPickItem(key, key))]);

		public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
		{
			OnAccept?.Invoke();
			Accepted.Add(request.Item.Key);

			return Task.CompletedTask;
		}
	}
}
