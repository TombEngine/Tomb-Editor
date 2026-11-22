using TombLib.Scripting.ClassicScript.Commands;

namespace TombLib.Scripting.Tests;

// The data is the language service's (its own tests hold the datasets); these tests hold the TombIDE side: what counts as an old or a
// new command, the order of the lists and the case rules the providers rely on.
[TestClass]
public class ClassicScriptCommandCatalogServiceTests
{
	private readonly ClassicScriptCommandCatalogService _service = new();

	[TestMethod]
	public void IsOldCommand_ClassifiesClassicCommandsAsOld()
	{
		Assert.IsTrue(_service.IsOldCommand("Legend"));
		Assert.IsTrue(_service.IsOldCommand("AnimatingMIP"));
		Assert.IsTrue(_service.IsOldCommand("Cut"));     // Commands without help text are classic commands too.
		Assert.IsTrue(_service.IsOldCommand("File"));
		Assert.IsTrue(_service.IsOldCommand("Layer2"));
	}

	[TestMethod]
	public void IsOldCommand_FmvIsOneClassicCommand()
	{
		Assert.IsTrue(_service.IsOldCommand("FMV"));
		Assert.AreEqual(1, _service.OldCommands.Count(name => name.Equals("FMV", StringComparison.OrdinalIgnoreCase)));
		Assert.AreEqual(0, _service.NewCommands.Count(name => name.Equals("FMV", StringComparison.OrdinalIgnoreCase)));
	}

	[TestMethod]
	public void IsOldCommand_ClassifiesDirectivesAndNgCommandsAsNotOld()
	{
		Assert.IsFalse(_service.IsOldCommand("AddEffect"));
		Assert.IsFalse(_service.IsOldCommand("Animation"));
		Assert.IsFalse(_service.IsOldCommand("CryptPersonalKey"));
		Assert.IsFalse(_service.IsOldCommand("#DEFINE"));
	}

	[TestMethod]
	public void IsNewCommand_IsTheOppositeAndAnUnknownCommandIsNew()
	{
		Assert.IsTrue(_service.IsNewCommand("AddEffect"));
		Assert.IsTrue(_service.IsNewCommand("#INCLUDE"));
		Assert.IsTrue(_service.IsNewCommand("definitely_not_a_real_command")); // Absent from both lists, as it always counted.
		Assert.IsFalse(_service.IsNewCommand("Legend"));
	}

	[TestMethod]
	public void NewCommands_ListTheDirectivesFirst()
	{
		CollectionAssert.AreEqual(new[] { "#DEFINE", "#FIRST_ID", "#INCLUDE" }, _service.NewCommands.Take(3).ToArray());
		Assert.IsTrue(_service.NewCommands.Contains("CryptPersonalKey"));
	}

	[TestMethod]
	public void OldCommands_ListTheClassicCommandsAlone_NotTheTopicsOfTheHelp()
	{
		Assert.AreEqual("AnimatingMIP", _service.OldCommands[0]);
		Assert.IsFalse(_service.OldCommands.Contains("Unknown", StringComparer.OrdinalIgnoreCase));
		Assert.IsFalse(_service.IsOldCommand("Unknown"));
		Assert.IsFalse(_service.NewCommands.Contains("Unknown", StringComparer.OrdinalIgnoreCase));
	}

	[TestMethod]
	public void Lists_HoldUniqueNonBlankNames()
	{
		foreach (IReadOnlyList<string> names in new[] { _service.NewCommands, _service.OldCommands, _service.Sections })
		{
			Assert.IsTrue(names.All(name => !string.IsNullOrWhiteSpace(name)));
			Assert.AreEqual(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
		}
	}

	[TestMethod]
	public void Sections_AreTheTenSectionsInOrder()
	{
		string[] expected =
		[
			"Language", "Level", "Options", "PCExtensions", "PSXExtensions", "Title",
			"Strings", "PSXStrings", "PCStrings", "ExtraNG"
		];

		CollectionAssert.AreEqual(expected, _service.Sections.ToArray());
	}

	[TestMethod]
	public void Lookups_AreCaseInsensitive()
	{
		Assert.IsTrue(_service.IsOldCommand("legend"));
		Assert.IsTrue(_service.IsOldCommand("LEGEND"));
		Assert.IsFalse(_service.IsOldCommand("addeffect"));
	}
}
