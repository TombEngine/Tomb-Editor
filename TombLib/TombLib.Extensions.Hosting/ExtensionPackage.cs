using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// A file with an extension that was checked and can be installed (<see cref="ExtensionPackageReader.Read"/>). The file stays open until this is disposed, so nobody can change it between the look of the user and
/// the installation.
/// </summary>
public sealed class ExtensionPackage : IDisposable
{
    private readonly ZipArchive _archive;
    private readonly IReadOnlyList<(string Path, ZipArchiveEntry Entry)> _files;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionPackage"/> class.
    /// </summary>
    /// <param name="manifest">What the description file says, to any of its programs.</param>
    /// <param name="programs">The names of the programs that it has something for.</param>
    /// <param name="archive">The open file.</param>
    /// <param name="files">The files in it, with their paths in the folder of the extension.</param>
    internal ExtensionPackage(ExtensionManifest manifest, IReadOnlyList<string> programs, ZipArchive archive, IReadOnlyList<(string Path, ZipArchiveEntry Entry)> files)
    {
        Manifest = manifest;
        Programs = programs;
        _archive = archive;
        _files = files;
    }

    /// <summary>Gets what the description file says. Its DLL is the one of the first of <see cref="Programs"/>.</summary>
    public ExtensionManifest Manifest { get; }

    /// <summary>Gets the names of the programs that it has something for, as the description file writes them.</summary>
    public IReadOnlyList<string> Programs { get; }

    /// <inheritdoc />
    public void Dispose()
        => _archive.Dispose();

    /// <summary>
    /// Writes the files.
    /// </summary>
    /// <param name="folder">The full path of a folder that does not exist yet.</param>
    internal void Unpack(string folder)
    {
        Directory.CreateDirectory(folder);

        foreach ((string path, ZipArchiveEntry entry) in _files)
        {
            string file = Path.Combine(folder, path);

            Directory.CreateDirectory(Path.GetDirectoryName(file)!);

            using Stream source = entry.Open();
            using FileStream target = File.Create(file);

            source.CopyTo(target);
        }
    }
}
