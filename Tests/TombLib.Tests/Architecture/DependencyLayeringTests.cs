using System.Reflection;
using System.Runtime.Versioning;
using Nickelony.CodeKit.Editor.Indentation;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Lua;
using TombLib.Scripting.TRX;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.ClassicScript;

namespace TombLib.Tests;

[TestClass]
public class DependencyLayeringTests
{
	private static readonly string[] HostAssemblyPrefixes = ["TombLib", "DarkUI", "TombIDE", "AvalonEdit", "ICSharpCode"];

	// The neutral core is the text model and the editor logic.
	private static readonly Assembly[] NeutralCoreAssemblies = [typeof(ITextSnapshot).Assembly, typeof(IndentationOperations).Assembly];

	[TestMethod]
	public void NeutralCore_HasNoHostOrUiDependency()
	{
		foreach (Assembly neutralCore in NeutralCoreAssemblies)
		{
			string[] forbidden = neutralCore.GetReferencedAssemblies()
				.Select(reference => reference.Name)
				.Where(name => HostAssemblyPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
				.ToArray();

			Assert.AreEqual(0, forbidden.Length, $"Neutral core {neutralCore.GetName().Name} references host assemblies: " + string.Join(", ", forbidden));
		}
	}

	[TestMethod]
	public void NeutralCore_IsNotWindowsTargeted()
	{
		foreach (Assembly neutralCore in NeutralCoreAssemblies)
		{
			TargetFrameworkAttribute? framework = neutralCore.GetCustomAttribute<TargetFrameworkAttribute>();

			Assert.IsNotNull(framework, $"Neutral core {neutralCore.GetName().Name} must carry a target framework attribute.");
			Assert.IsFalse(framework.FrameworkName.Contains("-windows", StringComparison.Ordinal), $"Neutral core {neutralCore.GetName().Name} must not be Windows-targeted: " + framework.FrameworkName);
		}
	}

	[TestMethod]
	public void IntelliSenseContracts_LiveInDependencyFreeAssembly()
	{
		Assembly intellisenseAssembly = typeof(IDiagnosticsProvider).Assembly;

		Assert.AreEqual("Nickelony.CodeKit.LanguageFeatures", intellisenseAssembly.GetName().Name, "Language feature contracts must live in the Nickelony.CodeKit.LanguageFeatures assembly.");

		string[] forbidden = intellisenseAssembly.GetReferencedAssemblies()
			.Select(reference => reference.Name)
			.Where(name => HostAssemblyPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
			.ToArray();

		Assert.AreEqual(0, forbidden.Length, "IntelliSense assembly references host assemblies: " + string.Join(", ", forbidden));
	}

	[TestMethod]
	public void UiAdapter_ReferencesNeutralCoreAndAvalonEdit()
	{
		Assembly uiAdapter = typeof(TextEditorBase).Assembly;

		Assert.IsNotNull(uiAdapter.GetReferencedAssemblies().FirstOrDefault(reference => reference.Name == "Nickelony.CodeKit.Editor"), "UI adapter must reference Nickelony.CodeKit.Editor.");
		Assert.IsNotNull(uiAdapter.GetReferencedAssemblies().FirstOrDefault(reference => reference.Name == "ICSharpCode.AvalonEdit"), "UI adapter must reference AvalonEdit.");
	}

	[TestMethod]
	public void LanguageProviders_ReferenceNeutralCore()
	{
		AssertProviderReferencesNeutralCore(typeof(ClassicScriptLanguageServices).Assembly);
		AssertProviderReferencesNeutralCore(typeof(GameFlowLanguageServices).Assembly);
		AssertProviderReferencesNeutralCore(typeof(TRXLanguageServices).Assembly);
		AssertProviderReferencesNeutralCore(typeof(LuaEditor).Assembly);
	}

	private static void AssertProviderReferencesNeutralCore(Assembly providerAssembly)
	{
		Assert.IsNotNull(
			providerAssembly.GetReferencedAssemblies().FirstOrDefault(reference => reference.Name == "Nickelony.CodeKit.Editor"),
			$"{providerAssembly.GetName().Name} must reference the neutral Nickelony.CodeKit.Editor assembly.");
	}
}
