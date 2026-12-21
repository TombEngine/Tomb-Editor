using System.IO;
using System.Text.RegularExpressions;
using TombEditor.Tests.Settings.Infrastructure;

namespace TombEditor.Tests.Settings;

/// <summary>
/// The test copy of the configuration of Tomb Editor (<see cref="LegacyConfigurationShape"/>) declares what <c>TombEditor/Configuration.cs</c> declares, so the
/// tests that read the old files through it read them as the editor does.
/// </summary>
[TestClass]
public sealed partial class LegacyConfigurationShapeTests
{
    [TestMethod]
    public void TheShapeDeclaresThePropertiesOfTheConfiguration_WithTheirTypesAndDefaults()
    {
        string root = FindRepositoryRoot();
        Dictionary<string, string> configuration = Properties(File.ReadAllText(Path.Combine(root, "TombEditor", "Configuration.cs")));
        Dictionary<string, string> shape = Properties(File.ReadAllText(Path.Combine(root, "Tests", "TombEditor.Core.Tests", "Settings", "Infrastructure", "LegacyConfigurationShape.cs")));

        Assert.IsTrue(configuration.Remove("UI_Hotkeys"), "The keys are the one property that the shape leaves out.");
        Assert.IsTrue(configuration.Count > 150, "The declarations of the configuration are found.");
        CollectionAssert.AreEquivalent(configuration.Keys.ToList(), shape.Keys.ToList());

        foreach ((string name, string declaration) in configuration)
            Assert.AreEqual(declaration, shape[name], name);
    }

    // The type and the default of each property, with the names that differ between the two files made equal.
    private static Dictionary<string, string> Properties(string source)
    {
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (Match match in PropertyPattern().Matches(source))
        {
            string type = match.Groups["type"].Value.Replace("?", string.Empty, StringComparison.Ordinal).Replace("NamedLayoutShape", "NamedLayout", StringComparison.Ordinal);
            string value = Regex.Replace(match.Groups["value"].Value, @"\s+", " ").Trim()
                .Replace("NamedLayoutShape", "NamedLayout", StringComparison.Ordinal)
                .Replace("WindowSizeDefault", "Window_SizeDefault", StringComparison.Ordinal);

            properties.Add(match.Groups["name"].Value, type + " = " + value);
        }

        return properties;
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Tomb Editor.slnx")))
                return folder.FullName;
        }

        throw new InvalidOperationException("The repository is not found above " + AppContext.BaseDirectory + ".");
    }

    [GeneratedRegex(@"public\s+(?<type>[\w\.\[\]<>?]+)\s+(?<name>\w+)\s*\{\s*get;\s*set;\s*\}\s*(=\s*(?<value>[^;]*))?;")]
    private static partial Regex PropertyPattern();
}
