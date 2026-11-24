using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The fenced code of the Markdown in a popup names a language of the workspace, and the editors colour it with the grammar of that language.
/// </summary>
[TestClass]
public class FenceGrammarTests
{
	[TestMethod]
	public void ANameThatIsTheIdOrTheDisplayNameOfALanguageOfTheWorkspace_GivesItsGrammarFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string? byId = documents.ResolveFenceGrammar("irisScript");

		Assert.IsNotNull(byId);
		Assert.IsTrue(File.Exists(byId), "The grammar file of the language is there.");
		Assert.AreEqual(byId, documents.ResolveFenceGrammar("IRISSCRIPT"), "The letter case does not matter.");
	});

	[TestMethod]
	public void ANameThatNoLanguageOfTheWorkspaceHas_GivesNoGrammar() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.IsNull(documents.ResolveFenceGrammar("nothing"));
		Assert.IsNull(documents.ResolveFenceGrammar(string.Empty));
	});
}
