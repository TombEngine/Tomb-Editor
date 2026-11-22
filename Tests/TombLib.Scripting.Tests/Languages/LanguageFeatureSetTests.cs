using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.Lsp.Provider.Abstractions;
using System.Reflection;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Tests.Languages;

[TestClass]
public class LanguageFeatureSetTests
{
	// The 29 slots of the CodeKit language sample, plus workspace diagnostics, workspace symbols and synchronization.
	private const int ExpectedSlotCount = 32;

	[TestMethod]
	public void FeatureSet_HasOneSlotPerCodeKitProviderOfTheSample()
	{
		PropertyInfo[] slots = GetSlots();

		Assert.AreEqual(ExpectedSlotCount, slots.Length, string.Join(", ", slots.Select(slot => slot.Name)));
	}

	[TestMethod]
	public void FeatureSet_NothingImplemented_EverySlotIsNull()
	{
		ILanguageFeatureSet features = new EmptyFeatureSet();

		foreach (PropertyInfo slot in GetSlots())
			Assert.IsNull(slot.GetValue(features), $"Slot {slot.Name} must default to null.");
	}

	[TestMethod]
	public void FeatureSet_EverySlotCanBeServedByOneLanguageServerProvider()
	{
		// Lua hands one language server provider to every slot, so each slot type must be a contract it implements.
		// Request-based diagnostics are the one exception: the server pushes diagnostics as a source instead.
		foreach (PropertyInfo slot in GetSlots().Where(slot => slot.PropertyType != typeof(IDiagnosticsProvider)))
		{
			Assert.IsTrue(
				slot.PropertyType.IsAssignableFrom(typeof(ILanguageServerFeatureProvider)),
				$"Slot {slot.Name} ({slot.PropertyType.Name}) is not served by ILanguageServerFeatureProvider.");
		}
	}

	[TestMethod]
	public void FeatureSet_IsAsyncDisposable()
		=> Assert.IsTrue(typeof(IAsyncDisposable).IsAssignableFrom(typeof(ILanguageFeatureSet)));

	[TestMethod]
	public void FeatureSet_HasNoCapabilitiesFlags()
	{
		string[] flags = typeof(ILanguageFeatureSet).GetProperties()
			.Where(property => property.PropertyType == typeof(bool) || property.Name.Contains("Capabilit", StringComparison.Ordinal))
			.Select(property => property.Name)
			.ToArray();

		Assert.AreEqual(0, flags.Length, string.Join(", ", flags));
	}

	private static PropertyInfo[] GetSlots()
		=> [.. typeof(ILanguageFeatureSet).GetProperties(BindingFlags.Public | BindingFlags.Instance)];

	private sealed class EmptyFeatureSet : ILanguageFeatureSet
	{
		public ValueTask DisposeAsync() => ValueTask.CompletedTask;
	}
}
