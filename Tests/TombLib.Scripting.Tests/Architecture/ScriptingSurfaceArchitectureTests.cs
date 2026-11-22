using Nickelony.CodeKit.Editor.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using System.Reflection;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Guards the public surface of the scripting libraries: feature implementations are sealed and the public API keeps no
/// legacy identifiers. The legacy UI project stays covered until it is deleted (T23); it is read as metadata, so this project
/// needs no reference to it (see <see cref="LegacyAssemblies"/>).
/// </summary>
[TestClass]
public class ScriptingSurfaceArchitectureTests
{
	// Interfaces whose implementations must be sealed. Type names are compared, so a test double with the same
	// interface name does not matter.
	private static readonly string[] s_featureContractNames =
	[
		nameof(ICompletionProvider),
		nameof(IHoverProvider),
		nameof(IDefinitionProvider),
		nameof(ISignatureHelpProvider),
		nameof(IDiagnosticsProvider),
		nameof(IDocumentFormatter)
	];

	[TestMethod]
	public void FeatureImplementationClasses_AreSealed()
	{
		string[] offending = [.. GetScriptingAssemblies()
			.SelectMany(static assembly => assembly.GetExportedTypes())
			.Where(static type => type.IsClass && !type.IsAbstract && !type.IsSealed && ImplementsAnyContract(type))
			.Select(static type => type.FullName ?? type.Name)
			.OrderBy(static name => name, StringComparer.Ordinal)];

		Assert.AreEqual(0, offending.Length, "Concrete feature implementation classes must be sealed: " + string.Join(", ", offending));
	}

	[TestMethod]
	public void PublicApi_ContainsNoForbiddenLegacyIdentifiers()
	{
		string[] offending = [.. GetScriptingAssemblies()
			.SelectMany(GetPublicApiIdentifiers)
			.Where(static identifier => ContainsForbiddenLegacyIdentifier(identifier))
			.Distinct(StringComparer.Ordinal)
			.OrderBy(static identifier => identifier, StringComparer.Ordinal)];

		Assert.AreEqual(0, offending.Length, "Public API contains forbidden legacy identifiers: " + string.Join(", ", offending));
	}

	private static bool ImplementsAnyContract(Type type)
		=> type.GetInterfaces().Any(interfaceType => s_featureContractNames.Contains(interfaceType.Name, StringComparer.Ordinal));

	private static IEnumerable<string> GetPublicApiIdentifiers(Assembly assembly)
	{
		const BindingFlags memberFlags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

		foreach (Type type in assembly.GetExportedTypes())
		{
			yield return type.Name;

			foreach (MemberInfo member in type.GetMembers(memberFlags))
			{
				yield return member.Name;

				if (member is not MethodBase method)
					continue;

				foreach (ParameterInfo parameter in method.GetParameters())
					yield return parameter.Name ?? string.Empty;
			}
		}
	}

	private static bool ContainsForbiddenLegacyIdentifier(string identifier)
	{
		return identifier.Contains("Autocomplete", StringComparison.OrdinalIgnoreCase)
			|| identifier.Contains("Intellisense", StringComparison.Ordinal)
			|| identifier.Contains("Gameflow", StringComparison.Ordinal)
			|| identifier.Contains("gameflow", StringComparison.Ordinal);
	}

	private static IEnumerable<Assembly> GetScriptingAssemblies()
	{
		yield return Assembly.Load(ScriptingAssemblies.Core);
		yield return LegacyAssemblies.LoadUi();

		foreach (string language in ScriptingAssemblies.Languages)
			yield return Assembly.Load(language);
	}
}
