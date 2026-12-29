using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TombLib.Updates;
using TombLib.WPF.Dialogs.Licenses;

namespace TestSupport;

/// <summary>
/// Compares the packages of a program with the list of the licenses, <c>TombLib/TombLib.WPF/Licenses/components.json</c>. The packages are read from the <c>*.deps.json</c> file of the program,
/// which the build writes and which lies beside the tests of the program too.
/// </summary>
/// <remarks>This file is linked into the test project of each program.</remarks>
internal static class ShippedPackages
{
    private const string ListPath = "TombLib/TombLib.WPF/Licenses/components.json";

    /// <summary>Fails when the program ships a package that the list does not name for it, or the list names a package for it that it does not ship.</summary>
    /// <param name="app">The program that the test project tests.</param>
    public static void AssertListed(SuiteApp app)
    {
        string program = Path.GetFileNameWithoutExtension(app.ExecutableName);
        Dictionary<string, string> shipped = Read(Path.Combine(AppContext.BaseDirectory, program + ".deps.json"));
        ShippedComponent[] listed = [.. ShippedComponentList.Load(ShippedComponentList.ProgramFolder).Components.Where(static component => component.Kind is ShippedComponentKind.Package)];

        Assert.IsTrue(shipped.Count > 20, $"{program}.deps.json names only {shipped.Count} packages, so this test reads it wrongly.");

        string[] unlisted = [.. shipped.Keys.Where(package => !listed.Any(component => component.IsPackage(package))).Order(StringComparer.OrdinalIgnoreCase)];

        Assert.AreEqual(0, unlisted.Length, $"""
            {program} ships packages whose licenses are not listed: {string.Join(", ", unlisted)}.
            What to do, for each of them:
            1. Read its license: the page of the package on nuget.org, the license file in the package, or the repository of its project.
            2. Add an entry of the kind "package" to {ListPath}: name, license (the SPDX id), copyright (as in the license text), link, texts, usedBy.
            3. Put the license text into the folder of the list, and also the notices (NOTICE, THIRD-PARTY-NOTICES) when the package has some. An entry can share a text that is there already.
            4. Write ExternalResources.md again: {Golden.UpdateVariable}=1 and the test ShippedComponentListTests of TombLib.Tests.
            When no source states a license, leave "license" and "texts" empty, say in "note" where you looked, and ask before you add the package.
            """);

        string[] missingProgram = [.. listed
            .Where(component => !component.IsUsedBy(app) && component.BroughtBy is null && shipped.Keys.Any(component.IsPackage))
            .Select(static component => component.Name)];

        Assert.AreEqual(0, missingProgram.Length, $"""
            {program} ships packages that {ListPath} lists only for other programs: {string.Join(", ", missingProgram)}.
            Add "{program}" to "usedBy" of these entries, and write ExternalResources.md again ({Golden.UpdateVariable}=1, ShippedComponentListTests of TombLib.Tests).
            """);

        string[] gone = [.. listed
            .Where(component => component.IsUsedBy(app) && !shipped.Keys.Any(component.IsPackage))
            .Select(static component => component.Name)];

        Assert.AreEqual(0, gone.Length, $"""
            {ListPath} lists packages for {program} that it does not ship (any more): {string.Join(", ", gone)}.
            Take "{program}" out of "usedBy" of these entries. When no program is left, delete the entry, and its texts when no other entry names them.
            Then write ExternalResources.md again ({Golden.UpdateVariable}=1, ShippedComponentListTests of TombLib.Tests).
            """);

        AssertSameLicenses(program, shipped, listed);
    }

    // A package can state its license as an SPDX id, and an update can change it. Where the packages of the build are not on this machine, there is nothing to compare.
    private static void AssertSameLicenses(string program, Dictionary<string, string> shipped, ShippedComponent[] listed)
    {
        string packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

        var differences = new List<string>();

        foreach ((string package, string version) in shipped)
        {
            string id = package.ToLowerInvariant();
            string path = Path.Combine(packages, id, version.ToLowerInvariant(), id + ".nuspec");

            if (!File.Exists(path))
                continue;

            string? stated = XDocument.Load(path).Descendants()
                .FirstOrDefault(static element => element.Name.LocalName == "license" && (string?)element.Attribute("type") == "expression")?.Value.Trim();

            ShippedComponent component = listed.First(component => component.IsPackage(package));

            if (stated is not null && !string.Equals(stated, component.License, StringComparison.OrdinalIgnoreCase))
                differences.Add($"{package} {version}: the package says {stated}, the list says {component.License ?? "nothing"}");
        }

        Assert.AreEqual(0, differences.Count, $"""
            Packages of {program} state another license than {ListPath}:
            {string.Join(Environment.NewLine, differences)}
            Correct the entry, and put the license text of this version into the folder of the list.
            """);
    }

    // The packages with files that ship on Windows, and the libraries that the projects reference as files, with their versions.
    private static Dictionary<string, string> Read(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));

        string target = document.RootElement.GetProperty("runtimeTarget").GetProperty("name").GetString()!;
        JsonElement files = document.RootElement.GetProperty("targets").GetProperty(target);
        var shipped = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (JsonProperty library in document.RootElement.GetProperty("libraries").EnumerateObject())
        {
            if (library.Value.GetProperty("type").GetString() is not ("package" or "reference") || !ShipsOnWindows(files.GetProperty(library.Name)))
                continue;

            string[] nameAndVersion = library.Name.Split('/');
            shipped[nameAndVersion[0]] = nameAndVersion[1];
        }

        return shipped;
    }

    private static bool ShipsOnWindows(JsonElement library)
    {
        if (library.TryGetProperty("runtime", out _) || library.TryGetProperty("native", out _))
            return true;

        return library.TryGetProperty("runtimeTargets", out JsonElement targets)
            && targets.EnumerateObject().Any(static file => file.Value.GetProperty("rid").GetString() is { } rid && rid.StartsWith("win", StringComparison.Ordinal));
    }
}
