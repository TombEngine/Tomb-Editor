using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.DocumentLinks;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.IO;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Composition;

[TestClass]
public class CompositionRootTests
{
	[TestMethod]
	public void AddScriptingStudio_RegistersEverySliceAndTheContainerValidates()
	{
		StaTest.Run(() =>
		{
			using ServiceProvider provider = BuildProvider(services => services.AddScriptingStudio());

			Assert.IsNotNull(provider.GetRequiredService<IUiDispatcher>());
			Assert.IsNotNull(provider.GetRequiredService<CommandHost>());
			Assert.IsNotNull(provider.GetRequiredService<IScriptingStudioHostFactory>());
			Assert.IsNotNull(provider.GetRequiredService<IrisScriptLabels>());
			Assert.IsTrue(provider.GetRequiredService<IReadOnlyList<IScriptLanguage>>().Count > 0);
		});
	}

	[TestMethod]
	public void EverySlice_ComposesOnItsOwn()
	{
		var dispatcher = new UiDispatcherStub();

		AssertComposes(services => services.AddStudioHosting().AddSingleton<ILocalizationService, StubLocalization>(), provider => provider.GetRequiredService<IScriptingStudioHostFactory>());
		AssertComposes(services => services.AddStudioLanguages().AddSingleton<ILocalizationService, StubLocalization>(), provider => provider.GetRequiredService<IReadOnlyList<IScriptLanguage>>());
		AssertComposes(services => services.AddSingleton<IUiDispatcher>(dispatcher).AddStudioCommands(), provider => provider.GetRequiredService<CommandHost>());
	}

	[TestMethod]
	public void ADispatcherRegisteredFirst_Wins()
	{
		var mine = new UiDispatcherStub();

		using ServiceProvider provider = BuildProvider(services => services.AddSingleton<IUiDispatcher>(mine).AddScriptingStudio());

		Assert.AreSame(mine, provider.GetRequiredService<IUiDispatcher>());
	}

	[TestMethod]
	public void ProjectScopedServices_AreNotSharedBetweenProjects()
	{
		using ServiceProvider provider = BuildProvider(services => services.AddScriptingStudio(new UiDispatcherStub()));
		var factory = provider.GetRequiredService<IScriptingStudioHostFactory>();

		IScriptingStudioHost first = factory.Create(new FakeProjectSource { DisplayName = "One" });
		IScriptingStudioHost second = factory.Create(new FakeProjectSource { DisplayName = "Two" });

		Assert.AreNotSame(first, second);
		Assert.AreSame(provider.GetRequiredService<CommandHost>(), provider.GetRequiredService<CommandHost>(), "The command host is one per application.");
	}

	[TestMethod]
	public void LanguageLabels_ComeFromTheLocalizationService()
	{
		using ServiceProvider provider = BuildProvider(services =>
		{
			services.AddSingleton<ILocalizationService>(new GermanLocalization());
			services.AddStudioLanguages();
		});

		Assert.AreEqual("Datei fehlt: {0}", provider.GetRequiredService<IrisScriptLabels>().FileNotFoundTooltipFormat);
	}

	[TestMethod]
	public void LanguageLabels_ATextThatTheStringTableLacksKeepsTheEnglishDefault()
	{
		using ServiceProvider provider = BuildProvider(services =>
		{
			services.AddSingleton<ILocalizationService, StubLocalization>();
			services.AddStudioLanguages();
		});

		// The stub answers the key itself, as the localizer answers the last segment of a missing key: no placeholder, no translation.
		Assert.AreEqual("{0} (file not found)", provider.GetRequiredService<IrisScriptLabels>().FileNotFoundTooltipFormat);
	}

	[TestMethod]
	public async Task AGermanLabel_ReachesTheTooltipOfAMissingInclude()
	{
		using ServiceProvider provider = BuildProvider(services =>
		{
			services.AddSingleton<ILocalizationService>(new GermanLocalization());
			services.AddStudioLanguages();
		});

		string root = Path.Combine(Path.GetTempPath(), "TombIdeStudioTests", Path.GetRandomFileName());
		string scriptFolder = Path.Combine(root, "Engine", "script");
		Directory.CreateDirectory(scriptFolder);
		File.WriteAllText(Path.Combine(scriptFolder, "script.txt"), "[Language]\r\nFile= 0,English.txt\r\n\r\n#INCLUDE \"missing.txt\"\r\n");

		try
		{
			IScriptLanguage language = provider.GetRequiredService<IReadOnlyList<IScriptLanguage>>().Single(static language => language.Id == IrisScriptIds.Language);
			var binding = new LanguageBinding(IrisScriptIds.Language, ".", ["*.txt"], []);
			var profile = new ScriptEngineProfile(new("trng"), [binding], [], [], [], null);
			var workspace = new ScriptWorkspace(root, scriptFolder, Path.Combine(root, "Engine"), profile, new ScriptResourceLocator(AppContext.BaseDirectory));
			LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new IrisScriptOptions(), new NoDocuments(), NullLogger.Instance);

			await using ILanguageFeatureSet features = language.CreateFeatures(context);

			string path = Path.Combine(scriptFolder, "script.txt");
			string text = File.ReadAllText(path);
			IReadOnlyList<DocumentLink> links = (await features.Features.DocumentLinks!.GetDocumentLinksAsync(new DocumentLinkRequest(DocumentUri.FromLocalPath(path), text)))!;

			Assert.AreEqual(1, links.Count);
			Assert.AreEqual("Datei fehlt: " + Path.Combine(scriptFolder, "missing.txt"), links[0].Tooltip, ignoreCase: true);
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	private static ServiceProvider BuildProvider(Action<IServiceCollection> compose)
	{
		var services = new ServiceCollection();
		services.AddSingleton<ILocalizationService, StubLocalization>();
		services.AddSingleton(WpfTestHost.Themes);
		services.AddStudioTestOptions();
		compose(services);
		services.TryAddSingleton<IUiDispatcher>(new UiDispatcherStub());
		services.AddLogging();

		// The same checks a host gets from the container in development: a scoped service never leaks into a singleton.
		return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
	}

	private static void AssertComposes(Action<IServiceCollection> compose, Func<IServiceProvider, object> resolve)
	{
		var services = new ServiceCollection();
		compose(services);
		services.TryAddSingleton<IUiDispatcher>(new UiDispatcherStub());
		services.AddLogging();

		using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

		Assert.IsNotNull(resolve(provider));
	}

	private sealed class GermanLocalization : ILocalizationService
	{
		public string? NamespaceName => null;

		public string? ComponentName => null;

		public ILocalizationService WithKeysFor(System.ComponentModel.INotifyPropertyChanged viewModel)
			=> this;

		public string this[string key]
			=> key == "~TombIDE.Controls.IrisScriptFileNotFoundTooltip" ? "Datei fehlt: {0}" : key;

		public bool TryGet(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
		{
			value = this[key];

			return true;
		}

		public string Format(string key, params object[] args)
			=> string.Format(this[key], args);
	}

	private sealed class NoDocuments : IDocumentSnapshotSource
	{
		public Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<ITextSnapshot?>(null);
	}
}
