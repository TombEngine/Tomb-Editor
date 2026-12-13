using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Text.Json;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

[TestClass]
public class HostingContractTests
{
	[TestMethod]
	public void HostingProject_ReferencesNothingInTombIdeShared()
	{
		// The restore result lists every project and package the contract resolves, the transitive ones included (plan T27).
		string assets = Path.Combine(FindRepositoryRoot(), "TombIDE", "TombIDE.ScriptingStudio.Hosting", "obj", "project.assets.json");

		using JsonDocument document = JsonDocument.Parse(File.ReadAllText(assets));
		string[] libraries = [.. document.RootElement.GetProperty("libraries").EnumerateObject().Select(static library => library.Name[..library.Name.IndexOf('/')])];

		CollectionAssert.DoesNotContain(libraries, "TombIDE.Shared");
		CollectionAssert.DoesNotContain(libraries, "TombIDE.ProjectMaster");
		CollectionAssert.DoesNotContain(libraries, "TombIDE.ScriptingStudio");
	}

	[TestMethod]
	public void ProjectScope_TakesTheSourceOnce()
	{
		var scope = new ProjectScope();
		var source = new FakeProjectSource();

		Assert.ThrowsException<InvalidOperationException>(() => scope.Source);

		scope.Initialize(source);

		Assert.AreSame(source, scope.Source);
		Assert.ThrowsException<InvalidOperationException>(() => scope.Initialize(new FakeProjectSource()));
	}

	[TestMethod]
	public void IndicateExternalChange_ReachesTheHost()
	{
		var services = new ServiceCollection();
		services.AddStudioHosting();
		services.AddSingleton<ILocalizationService, StubLocalization>();
		using ServiceProvider provider = services.BuildServiceProvider();

		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());
		int raised = 0;
		host.ExternalContentChanged += (_, _) => raised++;

		var scopeField = typeof(ScriptingStudioHost).GetField("_scope", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
		var scope = (AsyncServiceScope)scopeField.GetValue(host)!;
		scope.ServiceProvider.GetRequiredService<ProjectScope>().IndicateExternalChange();

		Assert.AreEqual(1, raised);
	}

	[TestMethod]
	public void PlaceholderMessage_IsInTheTombIdeStringTable()
	{
		TombLib.WPF.AppLocalization.Instance.LoadLanguage("en");

		string message = TombLib.WPF.AppLocalization.Instance["TombIDE.StudioPlaceholder.Message"];

		Assert.AreNotEqual("Message", message, "The key is missing from TombIDE.json (the localizer answers the last key segment).");
		Assert.IsTrue(message.Length > "Message".Length);
	}

	[TestMethod]
	public void RegisteringTheHostingSlice_NeedsNoOtherSlice()
	{
		var services = new ServiceCollection();
		services.AddStudioHosting();

		using ServiceProvider provider = services.BuildServiceProvider();

		Assert.IsNotNull(provider.GetRequiredService<IScriptingStudioHostFactory>());
	}

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);

		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
			directory = directory.Parent;

		return directory?.FullName ?? throw new DirectoryNotFoundException("The repository root was not found.");
	}
}
