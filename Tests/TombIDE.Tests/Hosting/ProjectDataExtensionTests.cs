using TestSupport;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions.Hosting;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// What an extension keeps in the project file, over the composition of the program: the settings of a build step and a list of what is still to do, which go with the project.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ProjectDataExtensionTests
{
	private const string Code = """
		#nullable enable
		using TombIDE.Extensions;

		public sealed class Entry(IOpenProjects projects, IOwnProjectData data, IExtensionMessages messages) : IExtension
		{
			private int _answers;

			public void Register(IExtensionRegistration registration)
			{
				Add("Read", async _ => await data.ReadAsync(projects.Front!.Id) is { } own ? own.Version + " " + own.ReadText() : "none");
				Add("Settings", _ => WriteAsync(ExtensionData.FromText(2, "{ \"zip\": true }")));
				Add("Clear", _ => WriteAsync(null));
				Add("Closed", async _ => (await data.WriteAsync(new ProjectId(Guid.NewGuid()), null)).Refusal.ToString()!);

				void Add(string name, Func<CommandRun, Task<string>> answer)
					=> registration.Add(new ExtensionCommand(name, name, async run =>
					{
						string text = await answer(run);

						messages.Show($"{++_answers}) {text}");
					}));
			}

			private async Task<string> WriteAsync(ExtensionData? own)
			{
				ProjectOutcome outcome = await data.WriteAsync(projects.Front!.Id, own);

				return $"{outcome.Kind} {outcome.Refusal} {outcome.Project?.Name} {outcome.Reason}".Trim();
			}
		}
		""";

	private const string Missing = """
		  "extensionData": [
		    {
		      "id": "test.todo",
		      "name": "To-do List",
		      "version": 7,
		      "data": "AP8H"
		    }
		  ]
		""";

	[TestMethod]
	[Timeout(180000)]
	public void TheDataGoesWithTheProject_AndWhatAMissingExtensionKeepsStaysAsItIs() => WpfTestHost.Run(() =>
	{
		using var workspace = new FixtureWorkspace();
		using var folder = new ExtensionFolder();
		string file = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { WithExternalLevel = false }, "First").TrprojPath;
		string id = folder.AddFor(["TombIDE"], "Packer", "TombIDE", Code, typeof(IOpenProjects).Assembly.Location);
		string plain;

		using (Ide ide = Start(folder, id))
		{
			file = Open(ide, file).ProjectFile;
			Assert.AreEqual("none", ide.Ask("Read"));
			Assert.AreEqual("NothingOpen", ide.Ask("Closed"));
			plain = File.ReadAllText(file);
			Assert.IsFalse(plain.Contains("extensionData", StringComparison.Ordinal));

			Assert.AreEqual("Done  First", ide.Ask("Settings"));
			Assert.AreEqual("Unchanged  First", ide.Ask("Settings"));
			StringAssert.Contains(File.ReadAllText(file), $"\"id\": \"{id}\"");
			Assert.AreEqual("Done  First", ide.Ask("Clear"));
			Assert.AreEqual(plain, File.ReadAllText(file));
		}

		string with = plain[..plain.LastIndexOf(']')] + "]," + Environment.NewLine + Missing.ReplaceLineEndings(Environment.NewLine) + Environment.NewLine + "}" + Environment.NewLine;

		File.WriteAllText(file, with);

		using (Ide ide = Start(folder, id))
		{
			var status = ide.Get<StatusBarViewModel>();
			ProjectSessionViewModel session = Open(ide, file);

			WpfTestHost.WaitUntil(() => status.Message.Contains("To-do List", StringComparison.Ordinal), "the message about the missing extension");
			Assert.IsFalse(status.Message.Contains("Packer", StringComparison.Ordinal));

			Assert.AreEqual("none", ide.Ask("Read"));
			Assert.AreEqual("Done  First", ide.Ask("Settings"));
			Assert.AreEqual("2 { \"zip\": true }", ide.Ask("Read"));
			Assert.IsTrue(File.ReadAllText(file).StartsWith(with[..with.LastIndexOf(" }", StringComparison.Ordinal)], StringComparison.Ordinal), "The data of the missing extension is as it was.");

			using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
				StringAssert.StartsWith(ide.Ask("Clear"), "Refused Failed First ");

			Assert.AreEqual("2 { \"zip\": true }", ide.Ask("Read"));
			Assert.AreEqual("Done  First", ide.Ask("Clear"));
			Assert.AreEqual(with, File.ReadAllText(file));

			Assert.IsTrue(WpfTestHost.Await(ide.Get<ShellViewModel>().CloseSessionAsync(session)));
			status.Report(string.Empty);
			WpfTestHost.Await(Open(ide, file).WhenStartedAsync());
			WpfTestHost.Flush();
			Assert.IsFalse(status.Message.Contains("To-do List", StringComparison.Ordinal), "It is said once.");
		}
	});

	private static Ide Start(ExtensionFolder folder, string id)
	{
		var ide = new Ide(folder, id);

		_ = ide.Start();
		ide.Get<ExtensionProgram>().AnnounceReady();
		ide.Get<MissingProjectExtensions>().Follow();
		Assert.AreEqual(1, ide.Get<ExtensionHost>().Running.Count, ide.Get<ExtensionHost>().Failures.FirstOrDefault()?.Reason);

		return ide;
	}

	private static ProjectSessionViewModel Open(Ide ide, string file)
		=> WpfTestHost.Await(ide.Get<ShellViewModel>().OpenProjectAsync(file)).Session ?? throw new AssertFailedException("The project did not open.");
}
