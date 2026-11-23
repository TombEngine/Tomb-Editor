using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Text.Json;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The language modules and their activation (plan 2.5, T17, T35, T37): which bindings the studio serves, which binding owns a file, what a module is
/// told, and the language a tab opens with.
/// </summary>
[TestClass]
public class LanguageModuleTests
{
	private static readonly string s_root = Path.Combine(Path.GetTempPath(), "language-module-tests");

	private static string Script => Path.Combine(s_root, "Script");

	private static ScriptWorkspace WorkspaceOf(ScriptEngineProfile profile)
		=> new(s_root, Script, Path.Combine(s_root, "Engine"), profile, new ScriptResourceLocator(AppContext.BaseDirectory));

	private static LanguageBindingRegistry RegistryOf(ScriptEngineProfile profile, params IStudioLanguageModule[] modules)
		=> new(WorkspaceOf(profile), modules, new DocumentAccess(new UiDispatcherStub()), NullLoggerFactory.Instance);

	// The tests serve their own profile and their own modules: the studio's real modules are taken out, so a fake module can stand for any language.
	internal static void ServeModules(IServiceCollection services, ScriptEngineProfile profile, params IStudioLanguageModule[] modules)
	{
		_ = services.AddSingleton(TestProfiles.CatalogOf(profile));
		_ = services.RemoveAll<IStudioLanguageModule>();

		foreach (IStudioLanguageModule module in modules)
			_ = services.AddScoped(_ => module);
	}

	[TestMethod]
	public async Task TheRegistry_ServesOnlyTheBindingsWhoseLanguageHasAModule()
	{
		var classic = new FakeLanguageModule("classicScript");

		await using LanguageBindingRegistry registry = RegistryOf(TestProfiles.ClassicScriptAndLua, classic);

		ActiveBinding binding = registry.Bindings.Single();

		Assert.AreEqual("classicScript", binding.Key.Language.Value);
		Assert.AreSame(classic, binding.Module);
		Assert.IsNull(registry.FindBinding(Path.Combine(Script, "Gameflow.lua")), "A file of a language without a module opens as plain text.");
		Assert.AreSame(binding, registry.FindBinding(Path.Combine(Script, "Script.txt")));
	}

	[TestMethod]
	public void TwoModulesOfOneLanguage_AreRefused()
	{
		var first = new FakeLanguageModule("lua");
		var second = new FakeLanguageModule("lua");

		Assert.ThrowsException<InvalidOperationException>(() => RegistryOf(TestProfiles.TwoLuaBindings, first, second));
	}

	[TestMethod]
	public async Task AFile_BelongsToTheFirstMatchingBindingInProfileOrder()
	{
		// Both bindings match every .txt file; the profile order decides (T37), and the exclude of the first one hands a file to the second.
		ScriptEngineProfile profile = TestProfiles.ClassicScriptAndLua with
		{
			Languages =
			[
				new LanguageBinding(new("alpha"), ".", ["**/*.txt"], ["Skipped/**"]),
				new LanguageBinding(new("beta"), ".", ["**/*.txt"], [])
			]
		};

		await using LanguageBindingRegistry registry = RegistryOf(profile, new FakeLanguageModule("alpha"), new FakeLanguageModule("beta"));

		Assert.AreEqual("alpha", registry.FindBinding(Path.Combine(Script, "a.txt"))!.Key.Language.Value);
		Assert.AreEqual("alpha", registry.FindBinding(Path.Combine(Script, "Deep", "a.txt"))!.Key.Language.Value);
		Assert.AreEqual("beta", registry.FindBinding(Path.Combine(Script, "Skipped", "a.txt"))!.Key.Language.Value);
		Assert.IsNull(registry.FindBinding(Path.Combine(Script, "a.json")));
		Assert.IsNull(registry.FindBinding(Path.Combine(Script, ".tide", "state", "a.txt")), "The state folder of the project belongs to no binding.");
	}

	[TestMethod]
	public async Task AnInactiveBindingThatMatchesFirst_StillShadowsTheLaterOnes()
	{
		// The first match owns the file even when no module serves its language: the file is plain text, not the file of a later binding.
		ScriptEngineProfile profile = TestProfiles.ClassicScriptAndLua with
		{
			Languages =
			[
				new LanguageBinding(new("unserved"), ".", ["**/*.txt"], []),
				new LanguageBinding(new("beta"), ".", ["**/*.txt"], [])
			]
		};

		await using LanguageBindingRegistry registry = RegistryOf(profile, new FakeLanguageModule("beta"));

		Assert.IsNull(registry.FindBinding(Path.Combine(Script, "a.txt")));
	}

	[TestMethod]
	public async Task TheBindingOptions_AreParsedByTheLanguage()
	{
		using JsonDocument document = JsonDocument.Parse("{ \"flavour\": \"mint\" }");

		ScriptEngineProfile profile = TestProfiles.ClassicScriptAndLua with
		{
			Languages = [new LanguageBinding(new("alpha"), ".", ["**/*.txt"], [], document.RootElement.Clone())]
		};

		await using LanguageBindingRegistry registry = RegistryOf(profile, new FakeLanguageModule("alpha"));

		Assert.AreEqual("{ \"flavour\": \"mint\" }", ((FakeLanguageModule.FakeOptions)registry.Bindings.Single().Options!).Text);
	}

	[TestMethod]
	public async Task TwoBindingsOfOneLanguage_HaveSeparateFeatureSets_CreatedOnFirstUse()
	{
		var lua = new FakeLanguageModule("lua");

		await using LanguageBindingRegistry registry = RegistryOf(TestProfiles.TwoLuaBindings, lua);

		Assert.AreEqual(2, registry.Bindings.Count);
		Assert.AreEqual(0, lua.FeaturesCreated, "A language starts nothing before something asks for its features.");

		ActiveBinding scripts = registry.FindBinding(Path.Combine(Script, "Scripts", "a.lua"))!;
		ActiveBinding extras = registry.FindBinding(Path.Combine(Script, "Extras", "b.lua"))!;

		Assert.AreNotSame(scripts, extras);
		Assert.AreSame(scripts.GetFeatures(), scripts.GetFeatures(), "One feature set for each binding.");
		Assert.AreEqual(1, lua.FeaturesCreated);
		Assert.AreNotSame(scripts.GetFeatures(), extras.GetFeatures());
		Assert.AreEqual(2, lua.FeaturesCreated);
		Assert.AreEqual(Path.Combine(Script, "Extras"), extras.Root);
	}

	[TestMethod]
	public void Activation_RegistersOnceForALanguage_AndActivatesEveryBinding_AndUndoesItInReverse() => WpfTestHost.RunAsync(async () =>
	{
		var log = new List<string>();
		var lua = new FakeLanguageModule("lua", log);

		await using StudioHarness studio = await StudioHarness.StartAsync(
			configure: services =>
			{
				ServeModules(services, TestProfiles.TwoLuaBindings, lua);
			});

		Assert.AreEqual(1, lua.RegisterCount, "A module registers once, whatever the number of its bindings.");
		Assert.AreEqual(2, lua.RegisteredBindings.Single().Count);
		CollectionAssert.AreEqual(new[] { "register lua", "activate lua:Scripts", "activate lua:Extras" }, log);

		_ = await studio.StopAsync();

		// The scope is gone: the activations are undone last in, first out.
		CollectionAssert.AreEqual(
			new[] { "register lua", "activate lua:Scripts", "activate lua:Extras", "deactivate lua:Extras", "deactivate lua:Scripts", "unregister lua" },
			log);
	});

	[TestMethod]
	public void AModuleThatFailsToRegister_IsLeftOut_AndTheOthersStillActivate() => WpfTestHost.RunAsync(async () =>
	{
		var broken = new FakeLanguageModule("classicScript") { ThrowOnRegister = true };
		var good = new FakeLanguageModule("lua");

		await using StudioHarness studio = await StudioHarness.StartAsync(
			configure: services =>
			{
				ServeModules(services, TestProfiles.ClassicScriptAndLua, broken, good);
			});

		Assert.AreEqual(1, broken.RegisterCount);
		Assert.AreEqual(0, broken.ActivatedBindings.Count, "A module that failed to register is not activated.");
		Assert.AreEqual(1, good.ActivatedBindings.Count);
	});

	[TestMethod]
	public void AModuleThatFailsToActivate_TakesWhatItRegisteredWithIt() => WpfTestHost.RunAsync(async () =>
	{
		var log = new List<string>();
		var broken = new FakeLanguageModule("classicScript", log) { ThrowOnActivate = true };
		var good = new FakeLanguageModule("lua");

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => ServeModules(services, TestProfiles.ClassicScriptAndLua, broken, good));

		CollectionAssert.Contains(log, "register classicScript");
		CollectionAssert.Contains(log, "unregister classicScript", "A module that failed leaves no registration behind.");
		CollectionAssert.Contains(log, "unregister classicScript");
		Assert.AreEqual(1, good.ActivatedBindings.Count, "The other modules activate.");
	});

	[TestMethod]
	public void ARegistrationThatFailsToDispose_DoesNotKeepTheOthersRegistered()
	{
		var disposed = new List<string>();
		var list = new DisposableList();

		_ = list.Add(new Probe("first", disposed, fails: false));
		_ = list.Add(new Probe("second", disposed, fails: true));
		_ = list.Add(new Probe("third", disposed, fails: false));

		_ = Assert.ThrowsException<AggregateException>(list.Dispose);

		CollectionAssert.AreEqual(new[] { "third", "second", "first" }, disposed, "Last in, first out, and every registration is tried.");
	}

	[TestMethod]
	public void ARegistrationThatThrowsHalfway_DisposesWhatItAddedBeforeTheExceptionGoesOn()
	{
		var disposed = new List<string>();

		InvalidOperationException failure = Assert.ThrowsException<InvalidOperationException>(() => DisposableList.Create(list =>
		{
			_ = list.Add(new Probe("first", disposed, fails: false));
			_ = list.Add(new Probe("second", disposed, fails: false));

			throw new InvalidOperationException("the third registration fails");
		}));

		StringAssert.Contains(failure.Message, "third");
		CollectionAssert.AreEqual(new[] { "second", "first" }, disposed, "Nothing stays registered.");
	}

	private sealed class Probe(string name, List<string> disposed, bool fails) : IDisposable
	{
		public void Dispose()
		{
			disposed.Add(name);

			if (fails)
				throw new InvalidOperationException(name + " does not dispose.");
		}
	}

	[TestMethod]
	public void ATab_OpensWithTheLanguageOfItsBinding_AndAFileNoBindingOwnsIsPlainText() => WpfTestHost.RunAsync(async () =>
	{
		var classic = new FakeLanguageModule("classicScript");

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services =>
		{
			ServeModules(services, TestProfiles.ClassicScriptAndLua, classic);
		});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string dataPath = Path.Combine(studio.ScriptFolder, "Data.json");
		File.WriteAllText(dataPath, "{}\r\n");

		ScriptEditorView script = DocumentSession.ViewOf(documents.Layout.FindTab(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Script.txt"))))!;
		ScriptEditorView data = DocumentSession.ViewOf(await documents.OpenAsync(dataPath))!;

		Assert.AreEqual("classicScript", script.ScriptLanguage.Id.Value);
		Assert.AreEqual(PlainTextLanguage.LanguageId, data.ScriptLanguage.Id);
		Assert.AreEqual(1, classic.FeaturesCreated, "One feature set serves the binding, however many tabs it has.");
	});

	[TestMethod]
	public void ARenameToAnotherBinding_GivesTheViewTheNewLanguage() => WpfTestHost.RunAsync(async () =>
	{
		var classic = new FakeLanguageModule("classicScript");
		var lua = new FakeLanguageModule("lua");

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services =>
		{
			ServeModules(services, TestProfiles.ClassicScriptAndLua, classic, lua);
		});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string notes = Path.Combine(studio.ScriptFolder, "Notes.txt");
		File.WriteAllText(notes, "x\r\n");

		var tab = (await documents.OpenAsync(notes))!;
		ScriptEditorView view = DocumentSession.ViewOf(tab)!;

		Assert.AreEqual("classicScript", view.ScriptLanguage.Id.Value);

		Assert.IsTrue(await documents.RenameAsync(tab.DocumentUri, Path.Combine(studio.ScriptFolder, "Notes.lua")));

		Assert.AreEqual("lua", view.ScriptLanguage.Id.Value);
		Assert.AreEqual(1, lua.FeaturesCreated);
	});
}
