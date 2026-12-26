using System.IO;
using TombEditor.Settings;
using TombLib.Utils;

namespace TombEditor.Tests.Settings.Infrastructure;

/// <summary>
/// A temporary folder of the settings files of Tomb Editor, which is deleted at the end of the test, and the old configuration files that the tests import.
/// </summary>
public sealed class SettingsFolder : IDisposable
{
    public SettingsFolder()
    {
        Folder = Path.Combine(Path.GetTempPath(), "TombEditorSettingsTests", Path.GetRandomFileName());
        Directory.CreateDirectory(Folder);
        Files = TombEditorSettingsFiles.InFolder(Folder);
    }

    public string Folder { get; }

    public TombEditorSettingsFiles Files { get; }

    /// <summary>Gets the path of a fixture of an old configuration file, as the test output holds it.</summary>
    public static string Fixture(string name)
        => Path.Combine(AppContext.BaseDirectory, "Settings", "Fixtures", name);

    /// <summary>
    /// Reads an old configuration file the way the earlier versions did: through the XML reader of <see cref="XmlUtils"/>, which keeps a text of white space, where the
    /// serializer's own reader of a stream would empty it.
    /// </summary>
    public static LegacyConfigurationShape Deserialize(string file)
        => XmlUtils.ReadXmlFile<LegacyConfigurationShape>(file);

    /// <summary>Copies a fixture to the place of the old configuration file of the folder.</summary>
    public void PlaceOldConfiguration(string fixture)
        => File.Copy(Fixture(fixture), Files.LegacyConfigurationFile, overwrite: true);

    public Task<TombEditorSettingsHost> StartAsync(LegacyThemeResolver? resolveTheme = null)
        => TombEditorSettingsHost.StartAsync(Files, resolveTheme);

    public void Dispose()
    {
        if (Directory.Exists(Folder))
            Directory.Delete(Folder, recursive: true);
    }
}
