using System.IO;
using System.Reflection;
using System.Windows.Forms;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.Shared.NewStructure;
using TombLib.LevelData;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The tab order of the Add level dialog of the Level Manager (phase 10 part C, owner decision): the level name, the custom file name, the script settings in the order that they are
/// drawn, then Create and Cancel. The dialog is a WinForms form of <c>TombIDE.ProjectMaster</c>, which the tests do not reference: the test loads the assembly that the build put next to
/// the executable and makes the form with stand-ins for the project and the service, as no file is touched before Create is pressed.
/// </summary>
[TestClass]
public class LevelSetupTabOrderTests
{
	private static readonly string[] s_expectedOrder =
	[
		"textBox_LevelName",
		"checkBox_CustomFileName",
		"textBox_CustomFileName",
		"checkBox_GenerateSection",
		"numeric_SoundID",
		"button_OpenAudioFolder",
		"checkBox_EnableHorizon",
		"button_Create",
		"button_Cancel"
	];

	[TestMethod]
	public void TheAddLevelDialog_IsWalkedByTab_FromTheNameToTheCustomNameToTheSettingsToCreateAndCancel() => WpfTestHost.Run(() =>
	{
		using Form form = CreateForm();

		string[] order = TabOrderOf(form);

		CollectionAssert.AreEqual(s_expectedOrder, order, "The order of Tab: " + string.Join(", ", order));
	});

	private static string[] TabOrderOf(Form form)
	{
		List<string> order = [];
		Control? current = form;

		for (int i = 0; i < 200; i++)
		{
			current = form.GetNextControl(current, forward: true);

			if (current is null)
				break;

			if (current.TabStop && s_expectedOrder.Contains(current.Name, StringComparer.Ordinal) && !order.Contains(current.Name))
				order.Add(current.Name);
		}

		return [.. order];
	}

	private static Form CreateForm()
	{
		Assembly projectMaster = LoadProjectMaster();
		Type formType = projectMaster.GetType("TombIDE.ProjectMaster.FormLevelSetup", throwOnError: true)!;
		Type serviceType = projectMaster.GetType("TombIDE.ProjectMaster.Services.Level.Setup.ILevelSetupService", throwOnError: true)!;

		// The form reads the version of the game to decide which settings it shows; a TRNG project shows all of them.
		object project = Stub.Create(typeof(IGameProject), name => name == "get_GameVersion" ? TRVersion.Game.TRNG : null);
		object service = Stub.Create(serviceType, _ => null);

		return (Form)Activator.CreateInstance(formType, project, service)!;
	}

	private static Assembly LoadProjectMaster()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);

		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
			directory = directory.Parent;

		Assert.IsNotNull(directory, "The solution folder was not found.");

		string configuration = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ? "BuildRelease" : "Build";
		string platform = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}x86{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ? "x86" : "x64";
		string path = Path.Combine(directory.FullName, $"{configuration} ({platform})", "net10.0-windows", "TombIDE.ProjectMaster.dll");

		Assert.IsTrue(File.Exists(path), "TombIDE.ProjectMaster.dll was not built next to the shared output folder.");

		return Assembly.LoadFrom(path);
	}

	/// <summary>Answers every member of an interface with a default, or with what the answer function gives for the name of the member.</summary>
	public class Stub : DispatchProxy
	{
		private Func<string, object?> _answer = static _ => null;

		public static object Create(Type interfaceType, Func<string, object?> answer)
		{
			object proxy = typeof(DispatchProxy)
				.GetMethods(BindingFlags.Public | BindingFlags.Static)
				.Single(static method => method.Name == nameof(DispatchProxy.Create) && method.GetGenericArguments().Length == 2)
				.MakeGenericMethod(interfaceType, typeof(Stub))
				.Invoke(null, null)!;

			((Stub)proxy)._answer = answer;

			return proxy;
		}

		protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
		{
			object? answer = _answer(targetMethod?.Name ?? string.Empty);

			if (answer is not null)
				return answer;

			Type? type = targetMethod?.ReturnType;

			return type is { IsValueType: true } && type != typeof(void) ? Activator.CreateInstance(type) : type == typeof(string) ? string.Empty : null;
		}
	}
}
