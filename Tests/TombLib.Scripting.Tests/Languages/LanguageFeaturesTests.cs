using Moq;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.Lsp.Provider.Abstractions;
using System.Reflection;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Tests.Languages;

[TestClass]
public class LanguageFeaturesTests
{
	// The slots of the CodeKit language sample, workspace diagnostics, the check of a whole script, workspace symbols, document synchronization and
	// the further contracts that a language server provider implements next to its providers.
	private const int ExpectedSlotCount = 38;

	[TestMethod]
	public void LanguageFeatures_HasOneSlotPerContractOfTheSampleAndTheServer()
	{
		PropertyInfo[] slots = GetSlots();

		Assert.AreEqual(ExpectedSlotCount, slots.Length, string.Join(", ", slots.Select(slot => slot.Name)));
	}

	[TestMethod]
	public void None_EverySlotIsNull()
	{
		foreach (PropertyInfo slot in GetSlots())
			Assert.IsNull(slot.GetValue(LanguageFeatures.None), $"Slot {slot.Name} must be null in None.");
	}

	[TestMethod]
	public void None_IsOneSharedInstance()
		=> Assert.AreSame(LanguageFeatures.None, LanguageFeatures.None);

	[TestMethod]
	public void LanguageFeatures_EverySlotIsAnInitOnlyNullableContract()
	{
		foreach (PropertyInfo slot in GetSlots())
		{
			Assert.IsTrue(slot.PropertyType.IsInterface, $"Slot {slot.Name} must be a CodeKit or server contract.");
			Assert.IsTrue(IsInitOnly(slot), $"Slot {slot.Name} must be init-only.");
			Assert.IsTrue(new NullabilityInfoContext().Create(slot).WriteState == NullabilityState.Nullable, $"Slot {slot.Name} must be nullable.");
		}
	}

	[TestMethod]
	public void LanguageFeatures_EverySlotCanBeServedByOneLanguageServerProvider()
	{
		// Lua hands one language server provider to every slot, so each slot type must be a contract it implements.
		// Diagnostics on request, for a file or for the whole script, are the exceptions: the server pushes diagnostics as a source instead.
		foreach (PropertyInfo slot in GetSlots().Where(slot => slot.PropertyType != typeof(IDiagnosticsProvider) && slot.PropertyType != typeof(IProjectCheck)))
		{
			Assert.IsTrue(
				slot.PropertyType.IsAssignableFrom(typeof(ILanguageServerFeatureProvider)),
				$"Slot {slot.Name} ({slot.PropertyType.Name}) is not served by ILanguageServerFeatureProvider.");
		}
	}

	[TestMethod]
	public void LanguageFeatures_ServerContractsOfTheProviderAreSlots()
	{
		// A host must reach file operations, workspace folders, will-save, refresh and color presentations without a type test.
		string[] expected = ["IFileOperationTarget", "IWorkspaceFolderTarget", "IWillSaveTarget", "IFeatureRefreshSource", "IColorPresentationProvider"];
		string[] slotTypes = [.. GetSlots().Select(slot => slot.PropertyType.Name)];

		foreach (string contract in expected)
			CollectionAssert.Contains(slotTypes, contract);
	}

	[TestMethod]
	public void LanguageFeatures_EveryContractOfTheServerProviderThatHasASlotTypeIsASlot()
	{
		// Every contract the language server provider implements next to its providers is a slot, except the ones that are not
		// feature slots: disposal, the capabilities source, the streaming workspace symbols and the semantic token range target.
		string[] notSlots =
		[
			nameof(IDisposable),
			nameof(IAsyncDisposable),
			nameof(ILanguageServerCapabilitiesSource),
			"IWorkspaceSymbolStreamingProvider",
			"IWorkspaceSymbolReadiness",
			nameof(ISemanticTokensRangeTarget)
		];

		Type[] slotTypes = [.. GetSlots().Select(slot => slot.PropertyType)];
		string[] missing = [.. typeof(ILanguageServerFeatureProvider).GetInterfaces()
			.Where(contract => !notSlots.Contains(contract.Name) && !slotTypes.Contains(contract))
			.Select(contract => contract.Name)];

		Assert.AreEqual(0, missing.Length, "The server provider implements contracts that no slot exposes: " + string.Join(", ", missing));
	}

	[TestMethod]
	public void LanguageFeatures_HasNoCapabilitiesFlags()
	{
		string[] flags = GetSlots()
			.Where(property => property.PropertyType == typeof(bool) || property.Name.Contains("Capabilit", StringComparison.Ordinal))
			.Select(property => property.Name)
			.ToArray();

		Assert.AreEqual(0, flags.Length, string.Join(", ", flags));
	}

	[TestMethod]
	public void LanguageFeatures_ObjectInitializerFillsASlotAndWithReplacesOne()
	{
		ICompletionProvider first = new Mock<ICompletionProvider>().Object;
		ICompletionProvider second = new Mock<ICompletionProvider>().Object;
		var features = new LanguageFeatures { Completion = first };

		LanguageFeatures replaced = features with { Completion = second };

		Assert.AreSame(first, features.Completion);
		Assert.AreSame(second, replaced.Completion);
		Assert.IsNull(replaced.Hover);
	}

	[TestMethod]
	public void LanguageFeatures_SetsWithTheSameProvidersAreEqual()
	{
		ICompletionProvider provider = new Mock<ICompletionProvider>().Object;

		Assert.AreEqual(new LanguageFeatures { Completion = provider }, new LanguageFeatures { Completion = provider });
		Assert.AreNotEqual(new LanguageFeatures { Completion = provider }, LanguageFeatures.None);
	}

	private static PropertyInfo[] GetSlots()
		=> [.. typeof(LanguageFeatures).GetProperties(BindingFlags.Public | BindingFlags.Instance)];

	private static bool IsInitOnly(PropertyInfo property)
		=> property.SetMethod?.ReturnParameter.GetRequiredCustomModifiers().Any(modifier => modifier.Name == "IsExternalInit") == true;
}
