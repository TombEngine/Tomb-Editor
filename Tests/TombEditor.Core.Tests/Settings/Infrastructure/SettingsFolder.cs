using System.IO;
using System.Xml.Serialization;
using TombEditor.Settings;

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

    /// <summary>Reads an old configuration file the way the earlier versions did.</summary>
    public static LegacyConfigurationShape Deserialize(string file)
    {
        using FileStream stream = File.OpenRead(file);

        return (LegacyConfigurationShape)new XmlSerializer(typeof(LegacyConfigurationShape)).Deserialize(stream)!;
    }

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
