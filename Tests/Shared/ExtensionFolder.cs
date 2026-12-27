using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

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

    /// <summary>Makes a description file.</summary>
    public static string Describe(string id, string name)
        => $$"""{ "id": "{{id}}", "name": "{{name}}", "version": "1.2", "author": "Someone", "description": "A test.", "programs": { "{{Program}}": "{{name}}.dll" } }""";

    /// <summary>Compiles a DLL against the libraries of this test run.</summary>
    public static void Compile(string file, string source, params string[] references)
    {
        IEnumerable<string> platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(System.IO.Path.PathSeparator)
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
