using TombLib.GeometryIO;
using TombLib.Services;

namespace TombLib.Tests.Services;

/// <summary>The file of the custom geometry presets: what the user saved is never replaced because it could not be read.</summary>
[TestClass]
public sealed class CustomGeometrySettingsPresetIOServiceTests
{
	private readonly CustomGeometrySettingsPresetIOService _service = new();
	private string _folder = string.Empty;
	private string _path = string.Empty;

	[TestInitialize]
	public void CreateFolder()
	{
		_folder = Directory.CreateTempSubdirectory("GeometryPresets").FullName;
		_path = Path.Combine(_folder, "Presets.xml");
	}

	[TestCleanup]
	public void DeleteFolder()
		=> Directory.Delete(_folder, recursive: true);

	[TestMethod]
	public void SavedPresetsAreReadBack_AndAMissingFileIsNoProblem()
	{
		var missing = _service.LoadPresets(_path);

		Assert.AreEqual(0, missing.Presets.Count);
		Assert.IsNull(missing.SetAsideAs);
		Assert.IsFalse(missing.IsUnavailable);

		Assert.IsTrue(_service.SavePresets(_path, [Preset()]));

		var loaded = _service.LoadPresets(_path);

		Assert.AreEqual("Mine", loaded.Presets.Single().Name);
		Assert.AreEqual(3.0f, loaded.Presets.Single().Settings.Scale);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("<ArrayOfIOGeometrySettingsPreset><IOGeometrySettingsPreset><Name>Mi")]
	[DataRow("<Other />")]
	public void ADamagedFileIsSetAside(string text)
	{
		File.WriteAllText(_path, text);

		var loaded = _service.LoadPresets(_path);

		Assert.AreEqual(0, loaded.Presets.Count);
		Assert.IsNotNull(loaded.SetAsideAs);
		Assert.AreEqual(text, File.ReadAllText(loaded.SetAsideAs));
		Assert.IsFalse(File.Exists(_path));
	}

	[TestMethod]
	public void ALockedFileStaysAsItIs()
	{
		Assert.IsTrue(_service.SavePresets(_path, [Preset()]));
		string text = File.ReadAllText(_path);

		using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
		{
			var loaded = _service.LoadPresets(_path);

			Assert.IsTrue(loaded.IsUnavailable);
			Assert.IsNull(loaded.SetAsideAs);
			Assert.IsFalse(_service.SavePresets(_path, []), "The service tells that it could not save.");
		}

		Assert.AreEqual(text, File.ReadAllText(_path));
		Assert.AreEqual(1, Directory.GetFiles(_folder).Length);
	}

	private static IOGeometrySettingsPreset Preset()
		=> new("Mine", new IOGeometrySettings { Scale = 3.0f }, isCustom: true);
}
