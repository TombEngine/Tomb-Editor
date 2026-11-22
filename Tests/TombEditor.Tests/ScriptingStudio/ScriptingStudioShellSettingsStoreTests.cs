using System.IO;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.WorkspaceProfile;
using TombIDE.Shared;
using TombIDE.Shared.Docking;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
public sealed class ScriptingStudioShellSettingsStoreTests
{
	[TestMethod]
	public void MissingSettingsFile_UsesLuaDisabledDefaults()
	{
		using var temporaryDirectory = TemporaryDirectory.Create();
		string settingsPath = Path.Combine(temporaryDirectory.Path, "settings.xml");
		var store = new XmlScriptingStudioShellSettingsStore(settingsPath);

		Assert.IsFalse(store.IsLuaEnabled(ScriptingWorkspaceKind.ClassicScript));
		Assert.IsFalse(store.IsLuaEnabled(ScriptingWorkspaceKind.TRX));
	}

	[TestMethod]
	public void CorruptSettingsFile_UsesLuaDisabledDefaults()
	{
		using var temporaryDirectory = TemporaryDirectory.Create();
		string settingsPath = Path.Combine(temporaryDirectory.Path, "settings.xml");
		File.WriteAllText(settingsPath, "<invalid");
		var store = new XmlScriptingStudioShellSettingsStore(settingsPath);

		Assert.IsFalse(store.IsLuaEnabled(ScriptingWorkspaceKind.ClassicScript));
		Assert.IsFalse(store.IsLuaEnabled(ScriptingWorkspaceKind.TRX));
	}

	[TestMethod]
	public void SaveAndReload_PreservesWorkspaceIsolationAndLuaDefault()
	{
		using var temporaryDirectory = TemporaryDirectory.Create();
		string settingsPath = Path.Combine(temporaryDirectory.Path, "settings.xml");
		var store = new XmlScriptingStudioShellSettingsStore(settingsPath);
		store.Save(ScriptingWorkspaceKind.ClassicScript, new ScriptingStudioShellWorkspaceSettings { LuaEnabled = true });

		var reloadedStore = new XmlScriptingStudioShellSettingsStore(settingsPath);

		Assert.IsTrue(reloadedStore.IsLuaEnabled(ScriptingWorkspaceKind.ClassicScript));
		Assert.IsFalse(reloadedStore.IsLuaEnabled(ScriptingWorkspaceKind.TRX));
		Assert.IsTrue(reloadedStore.IsLuaEnabled(ScriptingWorkspaceKind.Lua));
	}

	[TestMethod]
	public void WorkspaceNeverOpenedInAnExistingSettingsFile_GetsTheDefaultDockLayout()
	{
		using var temporaryDirectory = TemporaryDirectory.Create();
		string settingsPath = Path.Combine(temporaryDirectory.Path, "settings.xml");
		var store = new XmlScriptingStudioShellSettingsStore(settingsPath);

		// The file exists (another workspace saved), so the missing-file path that writes the defaults does not run.
		store.Save(ScriptingWorkspaceKind.TRX, new ScriptingStudioShellWorkspaceSettings());

		ScriptingStudioShellWorkspaceSettings classicScript = store.Load(ScriptingWorkspaceKind.ClassicScript, DefaultLayouts.ClassicScriptLayout);

		Assert.AreEqual(DefaultLayouts.ClassicScriptLayout.Regions.Count, classicScript.DockPanelState.Regions.Count);
		Assert.IsTrue(classicScript.DockPanelState.Regions.Any(region => region.Area == DarkDockArea.Left && region.Size.Width > 0));
	}

	[TestMethod]
	public void WorkspaceWithASavedDockLayout_KeepsIt()
	{
		using var temporaryDirectory = TemporaryDirectory.Create();
		string settingsPath = Path.Combine(temporaryDirectory.Path, "settings.xml");
		var store = new XmlScriptingStudioShellSettingsStore(settingsPath);
		var saved = new DockPanelState();
		saved.Regions.Add(new DockRegionState(DarkDockArea.Left, new System.Drawing.Size(333, 100)));
		store.Save(ScriptingWorkspaceKind.ClassicScript, new ScriptingStudioShellWorkspaceSettings { DockPanelState = saved });

		ScriptingStudioShellWorkspaceSettings loaded = store.Load(ScriptingWorkspaceKind.ClassicScript, DefaultLayouts.ClassicScriptLayout);

		Assert.AreEqual(1, loaded.DockPanelState.Regions.Count);
		Assert.AreEqual(333, loaded.DockPanelState.Regions[0].Size.Width);
	}

	private sealed class TemporaryDirectory : IDisposable
	{
		private TemporaryDirectory(string path)
		{
			Path = path;
		}

		public string Path { get; }

		public static TemporaryDirectory Create()
			=> new(Directory.CreateTempSubdirectory("TombEditor-Settings-").FullName);

		public void Dispose()
		{
			if (Directory.Exists(Path))
				Directory.Delete(Path, recursive: true);
		}
	}
}