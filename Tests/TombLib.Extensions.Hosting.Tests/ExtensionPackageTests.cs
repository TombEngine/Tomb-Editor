using System.IO.Compression;
using System.Text;
using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The files with an extension: what they show before the installation, and that a damaged or hostile one is refused before anything is written.
/// </summary>
[TestClass]
public sealed class ExtensionPackageTests
{
    private const string Description = """{ "id": "Someone.Backup", "name": "Backup", "version": "1.2", "author": "Someone", "description": "Copies.", "programs": { "TestProgram": "Backup.dll", "WadTool": "Backup.dll" } }""";

    [TestMethod]
    public void AFileShowsWhatItHolds_AndNothingIsWritten()
    {
        using var rig = new ExtensionRig();
        string file = Pack(rig, ("extension.json", Text(Description)), ("Backup.dll", Library(rig)), ("Texts/en.json", Text("{}")), ("Texts/", []));

        using (ExtensionPackage package = Read(rig, file))
        {
            Assert.AreEqual(("Someone.Backup", "Backup", "1.2", "Someone"), (package.Manifest.Id, package.Manifest.Name, package.Manifest.Version, package.Manifest.Author));
            CollectionAssert.AreEqual(new[] { "WadTool", "TestProgram" }, package.Programs.ToArray());
            Assert.ThrowsException<IOException>(() => File.OpenWrite(file), "Nobody changes the file while the user looks at it.");
        }

        AssertNothingWritten(rig);
    }

    [TestMethod]
    [DataRow("../Other/evil.dll")]
    [DataRow("..\\evil.dll")]
    [DataRow("Texts/../../evil.dll")]
    [DataRow("/evil.dll")]
    [DataRow("\\\\server\\share\\evil.dll")]
    [DataRow("C:/evil.dll")]
    [DataRow("C:evil.dll")]
    [DataRow("evil.dll:stream")]
    [DataRow("Texts//evil.dll")]
    [DataRow("./evil.dll")]
    [DataRow("Texts/evil.dll.")]
    [DataRow("Texts /evil.dll")]
    [DataRow("NUL")]
    [DataRow("Texts/com1.txt")]
    [DataRow("a\u0001b.txt")]
    [DataRow("backup.DLL")]
    public void AFileWithSuchAName_IsRefused(string name)
    {
        using var rig = new ExtensionRig();

        AssertRefused(rig, Pack(rig, ("extension.json", Text(Description)), ("Backup.dll", Library(rig)), (name, Text("evil"))), "");
    }

    [TestMethod]
    public void ANameThatIsTooLong_IsRefused()
    {
        using var rig = new ExtensionRig();

        AssertRefused(rig, Pack(rig, ("extension.json", Text(Description)), ("Backup.dll", Library(rig)), (new string('a', 151), Text("evil"))), "not allowed");
    }

    [TestMethod]
    public void TooManyBytes_AreCountedAsTheyComeOut()
    {
        using var rig = new ExtensionRig();
        byte[] library = Library(rig);
        string file = Pack(rig, ("extension.json", Text(Description)), ("Backup.dll", library), ("zeros.bin", new byte[4 * 1024 * 1024]));

        Assert.IsTrue(new FileInfo(file).Length < 1024 * 1024, "The file is small.");
        StringAssert.Contains(Assert.ThrowsException<InvalidDataException>(() => ExtensionPackageReader.Read(file, rig.Environment, 2 * 1024 * 1024)).Message, "2 MB");

        // The archive says that the big file has ten bytes.
        byte[] content = File.ReadAllBytes(file);
        byte[] size = BitConverter.GetBytes(4 * 1024 * 1024);

        for (int i = content.AsSpan().IndexOf(size); i >= 0; i = content.AsSpan().IndexOf(size))
            BitConverter.GetBytes(10).CopyTo(content, i);

        File.WriteAllBytes(file, content);
        AssertRefused(rig, file, "");
    }

    [TestMethod]
    public void TooManyFiles_AreRefused()
    {
        using var rig = new ExtensionRig();

        AssertRefused(rig, Pack(rig, [.. Enumerable.Range(0, ExtensionPackageReader.MaximumFiles + 1).Select(static number => ($"{number}.txt", Array.Empty<byte>()))]), "more than 10000 files");
    }

    [TestMethod]
    public void WhatIsNoExtension_IsRefusedWithTheReason()
    {
        using var rig = new ExtensionRig();
        byte[] library = Library(rig);
        string text = Path.Combine(rig.Extensions.Path, "..", Path.GetRandomFileName());

        File.WriteAllText(text, "This is no archive.");
        AssertRefused(rig, text, "no archive");
        AssertRefused(rig, Pack(rig, ("Backup.dll", library)), "extension.json is missing");
        AssertRefused(rig, Pack(rig, ("Backup/extension.json", Text(Description)), ("Backup/Backup.dll", library)), "at its top");
        AssertRefused(rig, Pack(rig, ("extension.json", Text("{ damaged")), ("Backup.dll", library)), "is damaged");
        AssertRefused(rig, Pack(rig, ("extension.json", Text(Description))), "Backup.dll is missing");
        AssertRefused(rig, Pack(rig, ("extension.json", Text(Description)), ("Backup.dll", Text("This is no DLL."))), "no .NET library");
        AssertRefused(rig, Pack(rig, ("extension.json", Text(Description.Replace("Someone.Backup", "../Backup"))), ("Backup.dll", library)), "The id");
        AssertRefused(rig, Pack(rig, ("extension.json", Text(Description.Replace("WadTool", "Paint"))), ("Backup.dll", library)), "Paint");
        AssertRefused(rig, Pack(rig, ("extension.json", Text(Description)), ("Backup.dll", library), ("texts", Text("A file.")), ("Texts/More/en.json", Text("{}"))), "a file and a folder with the name Texts");
    }

    [TestMethod]
    public void AnExtensionForAnotherVersionOfTheLibrary_IsRefused()
    {
        using var rig = new ExtensionRig();
        string folder = rig.Extensions.AddDescription("Libraries", "{}");
        string library = Path.Combine(folder, "TombLib.Extensions.dll");
        string file = Path.Combine(folder, "Backup.dll");

        ExtensionFolder.Compile(library, "[assembly: System.Reflection.AssemblyVersion(\"9.0\")] public class Base { }");
        ExtensionFolder.Compile(file, "public class Entry : Base { }", library);

        byte[] content = File.ReadAllBytes(file);

        Directory.Delete(folder, recursive: true);
        AssertRefused(rig, Pack(rig, ("extension.json", Text(Description)), ("Backup.dll", content)), "TombLib.Extensions 9.0");
    }

    [TestMethod]
    public void ALibraryWithALengthThatCannotBe_IsDamaged()
    {
        using var rig = new ExtensionRig();
        byte[] library = Library(rig);

        // The length of the version text, twelve bytes after the mark of the metadata.
        library[library.AsSpan().IndexOf("BSJB"u8) + 12] = 255;

        AssertRefused(rig, Pack(rig, ("extension.json", Text(Description)), ("Backup.dll", library)), "is damaged or no .NET library");
    }

    [TestMethod]
    public void AChangedByte_IsFound()
    {
        using var rig = new ExtensionRig();
        string file = Pack(rig, CompressionLevel.NoCompression, ("extension.json", Text(Description)), ("Backup.dll", Library(rig)), ("notes.txt", Text("Some notes of the author.")));
        byte[] content = File.ReadAllBytes(file);

        content[content.AsSpan().IndexOf("notes of"u8)] ^= 1;
        File.WriteAllBytes(file, content);
        AssertRefused(rig, file, "notes.txt");

        File.WriteAllBytes(file, content[..(content.Length / 2)]);
        AssertRefused(rig, file, "damaged");
    }

    internal static string Pack(ExtensionRig rig, params (string Name, byte[] Content)[] files)
        => Pack(rig, CompressionLevel.Optimal, files);

    internal static byte[] Text(string text)
        => Encoding.UTF8.GetBytes(text);

    private static string Pack(ExtensionRig rig, CompressionLevel level, params (string Name, byte[] Content)[] files)
    {
        // Beside the folder of the extensions, where a test looks for what was written.
        string file = rig.Extensions.Path + Path.GetRandomFileName() + "." + ExtensionPackageReader.FileType;

        using ZipArchive archive = ZipFile.Open(file, ZipArchiveMode.Create);

        foreach ((string name, byte[] content) in files)
        {
            using Stream stream = archive.CreateEntry(name, level).Open();

            stream.Write(content);
        }

        return file;
    }

    private static ExtensionPackage Read(ExtensionRig rig, string file)
        => rig.Get<ExtensionInstaller>().Open(file);

    private static byte[] Library(ExtensionRig rig)
    {
        string folder = rig.Extensions.Add("Library", ExtensionFolder.OneCommand);
        byte[] content = File.ReadAllBytes(Path.Combine(folder, "Library.dll"));

        Directory.Delete(folder, recursive: true);

        return content;
    }

    private static void AssertRefused(ExtensionRig rig, string file, string reason)
    {
        StringAssert.Contains(Assert.ThrowsException<InvalidDataException>(() => Read(rig, file).Dispose()).Message, reason);
        AssertNothingWritten(rig);

        // Nobody holds the file any more.
        File.Delete(file);
    }

    private static void AssertNothingWritten(ExtensionRig rig)
        => Assert.AreEqual(0, Directory.GetFileSystemEntries(rig.Extensions.Path).Length);
}
