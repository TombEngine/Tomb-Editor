#nullable enable

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Extensions;

namespace TestSupport;

/// <summary>
/// A temporary folder of extensions, whose DLLs are compiled from the source that a test gives.
/// </summary>
internal sealed class ExtensionFolder : IDisposable
{
    /// <summary>The source of an extension with one command.</summary>
    public const string OneCommand = """
        public sealed class Entry : IExtension
        {
            public void Register(IExtensionRegistration registration)
                => registration.Add(new ExtensionCommand("Run", "Run it", _ => Task.CompletedTask) { DefaultKey = "Ctrl+Alt+R" });
        }
        """;

    /// <summary>The source of an extension whose command shows <see cref="EnginesAnswer"/> when the program knows the engines.</summary>
    public const string EnginesCode = """
        public sealed class Entry(IEngineCatalog engines, IExtensionMessages messages) : IExtension
        {
            public void Register(IExtensionRegistration registration)
                => registration.Add(new ExtensionCommand("Ask", "Ask", _ =>
                {
                    string answer = "";

                    foreach (EngineInfo engine in engines.Engines)
                    {
                        if (engine.Name is "TR1" or "TR4" or "TR5")
                            answer += engine.Name + "=" + engine.MaxRooms + " ";
                    }

                    messages.Show(answer + engines.GetSlots("TR4")[0].Name);
                    return Task.CompletedTask;
                }));
        }
        """;

    /// <summary>What the command of <see cref="EnginesCode"/> shows: the most rooms of three engines and the name of the first slot of one.</summary>
    public const string EnginesAnswer = "TR1=1024 TR4=1023 TR5=1023 LARA";

    /// <summary>The name of the program that the description files name.</summary>
    public const string Program = "TestProgram";

    private const string Usings = "using System; using System.Threading; using System.Threading.Tasks; using TombLib.Extensions;\n";

    /// <summary>Gets the folder that has one folder for each extension.</summary>
    public string Path { get; } = Directory.CreateTempSubdirectory("Extensions").FullName;

    /// <summary>Writes the folder of an extension with a description file and a DLL.</summary>
    /// <returns>The folder of the extension.</returns>
    public string Add(string name, string source, string? id = null, params string[] references)
    {
        string folder = AddDescription(name, Describe(id ?? "test." + name, name));

        Compile(System.IO.Path.Combine(folder, name + ".dll"), Usings + source, references);

        return folder;
    }

    /// <summary>Writes the folder of an extension with a description file and no DLL.</summary>
    /// <returns>The folder of the extension.</returns>
    public string AddDescription(string name, string description)
    {
        string folder = Directory.CreateDirectory(System.IO.Path.Combine(Path, name)).FullName;

        File.WriteAllText(System.IO.Path.Combine(folder, "extension.json"), description);

        return folder;
    }

    /// <summary>
    /// Writes the folder of an extension for Tomb Editor and WadTool. Only the DLL for one of them can be loaded, so a test shows that the program leaves the other one alone.
    /// </summary>
    /// <returns>The id of the extension.</returns>
    public string AddForBothEditors(string name, string program, string source, params string[] references)
        => AddFor(["TombEditor", "WadTool"], name, program, source, references);

    /// <summary>
    /// Writes the folder of an extension for several programs. Only the DLL for one of them can be loaded.
    /// </summary>
    /// <returns>The id of the extension.</returns>
    public string AddFor(IReadOnlyList<string> programs, string name, string program, string source, params string[] references)
    {
        string id = "test." + name;
        string folder = AddDescription(name, $$"""
            {
                "id": "{{id}}", "name": "{{name}}", "version": "1.2", "author": "Someone", "description": "A test.",
                "programs": { {{string.Join(", ", programs.Select(each => $"\"{each}\": \"{name}.{each}.dll\""))}} }
            }
            """);

        foreach (string each in programs)
        {
            string file = System.IO.Path.Combine(folder, $"{name}.{each}.dll");

            if (each == program)
                Compile(file, Usings + source, references);
            else
                File.WriteAllText(file, "This is no DLL.");
        }

        return id;
    }

    /// <summary>Adds properties to the description file of an extension, such as <c>"shares"</c>. One that the file has already gets the new value.</summary>
    public static void AddToDescription(string folder, string properties)
    {
        string file = System.IO.Path.Combine(folder, "extension.json");

        File.WriteAllText(file, $"{File.ReadAllText(file).TrimEnd()[..^1]}, {properties} }}");
    }

    /// <summary>Writes the <c>.deps.json</c> that a build makes for an extension without references that it copies.</summary>
    public static void AddDependencies(string folder, string name)
        => File.WriteAllText(System.IO.Path.Combine(folder, name + ".deps.json"), $$"""
            {
                "runtimeTarget": { "name": ".NETCoreApp,Version=v10.0", "signature": "" },
                "compilationOptions": { },
                "targets": { ".NETCoreApp,Version=v10.0": { "{{name}}/1.0.0": { "runtime": { "{{name}}.dll": { } } } } },
                "libraries": { "{{name}}/1.0.0": { "type": "project", "serviceable": false, "sha512": "" } }
            }
            """);

    /// <summary>Makes a description file.</summary>
    public static string Describe(string id, string name)
        => $$"""{ "id": "{{id}}", "name": "{{name}}", "version": "1.2", "author": "Someone", "description": "A test.", "programs": { "{{Program}}": "{{name}}.dll" } }""";

    /// <summary>Compiles a DLL against the libraries of this test run.</summary>
    public static void Compile(string file, string source, params string[] references)
    {
        // A test run that starts from another program has the library beside the tests and not in the list.
        IEnumerable<string> platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(System.IO.Path.PathSeparator)
            .Append(typeof(IExtension).Assembly.Location)
            .DistinctBy(System.IO.Path.GetFileName)
            .Where(assembly => !references.Any(own => System.IO.Path.GetFileName(own) == System.IO.Path.GetFileName(assembly)));

        var compilation = CSharpCompilation.Create(
            System.IO.Path.GetFileNameWithoutExtension(file),
            [CSharpSyntaxTree.ParseText(source)],
            platform.Concat(references).Select(static assembly => MetadataReference.CreateFromFile(assembly)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var result = compilation.Emit(file);

        Assert.IsTrue(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
    }

    /// <summary>Deletes the folder. Windows keeps the DLLs of the extensions that ran locked until the process ends, and their folders stay.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
