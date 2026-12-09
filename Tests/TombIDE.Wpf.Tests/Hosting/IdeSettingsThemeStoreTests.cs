using System.IO;
using TombIDE.Core.Settings;
using TombIDE.Wpf.Hosting;
using TombLib.Theming.Wpf;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The color theme of the window is one id in <c>IdeSettings.json</c> (R9 plan, section 4): read once before the application exists, saved when the user picks a theme.
/// </summary>
[TestClass]
public class IdeSettingsThemeStoreTests
{
	[TestMethod]
	public void ASettingsFileWithoutATheme_ReadsNull_AndTheStoreHoldsNone()
	{
		using var folder = new TempFolder();
		var settings = new IdeSettingsStore(folder.Path);

		Assert.IsNull(IdeSettingsThemeStore.ReadStoredId(settings));
		Assert.IsNull(new IdeSettingsThemeStore(settings, initialId: null).Load());
	}

	[TestMethod]
	public void Save_WritesTheIdIntoTheSettingsFile_KeepsTheOtherSettings_AndLoadReturnsIt()
	{
		using var folder = new TempFolder();
		var settings = new IdeSettingsStore(folder.Path);

		_ = settings.UpdateAsync(static current => current with { VsCodePath = "code" }).GetAwaiter().GetResult();

		var store = new IdeSettingsThemeStore(settings, initialId: null);

		store.SaveAsync("user.midnight").AsTask().GetAwaiter().GetResult();

		Assert.AreEqual("user.midnight", store.Load(), "The store returns what was saved, so the way back from a preview applies it.");

		// A second reader of the file, as the next start is, sees the id and the setting that was already there.
		var next = new IdeSettingsStore(folder.Path);

		Assert.AreEqual("user.midnight", IdeSettingsThemeStore.ReadStoredId(next));
		Assert.AreEqual("code", next.LoadAsync().GetAwaiter().GetResult().VsCodePath);
		StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Path, IdeSettingsStore.FileName)), "\"colorTheme\": \"user.midnight\"");
	}

	[TestMethod]
	public void TheStoreStartsOnTheIdThatWasReadAtStartup()
	{
		using var folder = new TempFolder();
		var settings = new IdeSettingsStore(folder.Path);

		_ = settings.UpdateAsync(static current => current with { ColorTheme = "darkui.light" }).GetAwaiter().GetResult();

		Assert.AreEqual("darkui.light", new IdeSettingsThemeStore(settings, IdeSettingsThemeStore.ReadStoredId(settings)).Load());
	}

	[TestMethod]
	public void TheTextRenderingChoice_IsAliasedByDefault_IsWrittenByName_KeepsTheOtherSettings_AndIsReadAtTheNextStart()
	{
		using var folder = new TempFolder();
		var settings = new IdeSettingsStore(folder.Path);

		_ = settings.UpdateAsync(static current => current with { ColorTheme = "darkui.classic" }).GetAwaiter().GetResult();

		Assert.AreEqual(TextRenderingChoice.Aliased, IdeSettingsTextRenderingStore.ReadChoice(IdeSettingsThemeStore.ReadStored(settings)), "No choice is stored: aliased, as Classic draws it.");

		var store = new IdeSettingsTextRenderingStore(settings, TextRenderingChoice.Aliased);

		store.SaveAsync(TextRenderingChoice.SmoothInScriptEditor).AsTask().GetAwaiter().GetResult();

		Assert.AreEqual(TextRenderingChoice.SmoothInScriptEditor, store.Load());

		var next = new IdeSettingsStore(folder.Path);
		IdeSettings stored = IdeSettingsThemeStore.ReadStored(next);

		Assert.AreEqual(TextRenderingChoice.SmoothInScriptEditor, IdeSettingsTextRenderingStore.ReadChoice(stored));
		Assert.AreEqual("darkui.classic", stored.ColorTheme, "The theme is kept.");
		StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Path, IdeSettingsStore.FileName)), "\"textRendering\": \"SmoothInScriptEditor\"");
	}

	[TestMethod]
	public void ANameThatNoChoiceHas_ReadsAsAliased()
		=> Assert.AreEqual(TextRenderingChoice.Aliased, IdeSettingsTextRenderingStore.ReadChoice(new IdeSettings { TextRendering = "Crisp" }));

	private sealed class TempFolder : IDisposable
	{
		public TempFolder()
		{
			Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tombide-theme-store-tests", Guid.NewGuid().ToString("N"));

			_ = Directory.CreateDirectory(Path);
		}

		public string Path { get; }

		public void Dispose()
		{
			try
			{
				Directory.Delete(Path, recursive: true);
			}
			catch (IOException)
			{
				// A folder that is still locked is left for the system to clean.
			}
		}
	}
}
